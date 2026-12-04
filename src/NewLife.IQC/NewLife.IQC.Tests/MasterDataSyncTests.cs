using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Contracts;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>主数据同步服务测试：供应商/物料批量 Upsert 幂等与本地字段保护。</summary>
public class MasterDataSyncTests
{
    [Fact(DisplayName = "主数据同步：供应商新增后重复推送转为更新")]
    public void Supplier_Upsert_IsIdempotent()
    {
        TestDb.NewDb();
        var service = new MasterDataSyncService();

        var first = service.SyncSuppliers(new List<SupplierSyncItem>
        {
            new() { SupplierCode = "SUP1", Name = "供应商一", IsActive = true }
        });
        var second = service.SyncSuppliers(new List<SupplierSyncItem>
        {
            new() { SupplierCode = "SUP1", Name = "供应商一改名" }
        });

        Assert.Equal(1, first.Inserted);
        Assert.Equal(0, first.Updated);
        Assert.Equal(0, second.Inserted);
        Assert.Equal(1, second.Updated);
        Assert.Equal("供应商一改名", Supplier.FindBySupplierCode("SUP1").Name);
    }

    [Fact(DisplayName = "主数据同步：供应商联系人不被同步覆盖")]
    public void Supplier_Contacts_NotOverwritten()
    {
        TestDb.NewDb();
        new Supplier { SupplierCode = "SUP2", Name = "供应商二", Enable = true }.Insert();
        new SupplierContact { SupplierCode = "SUP2", ContactName = "本地联系人", Email = "local@iqc.cn", IsPrimary = true }.Insert();

        new MasterDataSyncService().SyncSuppliers(new List<SupplierSyncItem>
        {
            new() { SupplierCode = "SUP2", Name = "ERP 名称" }
        });

        var contact = SupplierContact.FindAllBySupplierCode("SUP2").Single();
        Assert.Equal("本地联系人", contact.ContactName);
        Assert.Equal("local@iqc.cn", contact.Email);
    }

    [Fact(DisplayName = "主数据同步：物料新增后重复推送转为更新")]
    public void ItemMaster_Upsert_IsIdempotent()
    {
        TestDb.NewDb();
        var service = new MasterDataSyncService();

        service.SyncItemMasters(new List<ItemMasterSyncItem>
        {
            new() { ItemCode = "M100", ItemName = "测试物料", Unit = "pcs" }
        });
        var second = service.SyncItemMasters(new List<ItemMasterSyncItem>
        {
            new() { ItemCode = "M100", ItemName = "测试物料改名" }
        });

        Assert.Equal(1, second.Updated);
        var itemMaster = ItemMaster.FindByItemCode("M100");
        Assert.Equal("测试物料改名", itemMaster.ItemName);
        Assert.Equal("pcs", itemMaster.Unit);
    }

    [Fact(DisplayName = "主数据同步：物料本地质量字段不被覆盖")]
    public void ItemMaster_LocalQualityFields_Protected()
    {
        TestDb.NewDb();
        new ItemMaster
        {
            ItemCode = "M200",
            ItemName = "本地物料",
            Specification = "本地规格",
            DefaultSupplierCode = "SUP-LOCAL",
            Enable = true
        }.Insert();

        new MasterDataSyncService().SyncItemMasters(new List<ItemMasterSyncItem>
        {
            new() { ItemCode = "M200", ItemName = "ERP物料", Specification = "ERP规格" }
        });

        var itemMaster = ItemMaster.FindByItemCode("M200");
        Assert.Equal("ERP物料", itemMaster.ItemName);
        Assert.Equal("SUP-LOCAL", itemMaster.DefaultSupplierCode);
    }

    [Fact(DisplayName = "主数据同步：批量写入后事务已提交不残留")]
    public void Sync_Transaction_IsCommitted()
    {
        TestDb.NewDb();

        var service = new MasterDataSyncService();
        service.SyncSuppliers(new List<SupplierSyncItem>
        {
            new() { SupplierCode = "SUP-T1", Name = "事务测试" }
        });

        // 事务未 Commit 会持续持有连接，后续写入会失败或不可见；
        // 这里再跑一批并断言两批数据都可见，间接证明上一批事务已正确提交释放。
        service.SyncSuppliers(new List<SupplierSyncItem>
        {
            new() { SupplierCode = "SUP-T2", Name = "事务测试二" }
        });

        Assert.NotNull(Supplier.FindBySupplierCode("SUP-T1"));
        Assert.NotNull(Supplier.FindBySupplierCode("SUP-T2"));
    }

    [Fact(DisplayName = "主数据同步：缺自然键的行跳过不中断批次")]
    public void Sync_SkipsInvalidRows()
    {
        TestDb.NewDb();
        var service = new MasterDataSyncService();

        var result = service.SyncSuppliers(new List<SupplierSyncItem>
        {
            new() { SupplierCode = "", Name = "无编码" },
            new() { SupplierCode = "SUP3", Name = "有效" }
        });

        Assert.Equal(1, result.Skipped);
        Assert.Equal(1, result.Inserted);
        Assert.Contains(result.Items, i => i.Action == "Skip" && i.Message!.Contains("编码为空"));
    }

    [Fact(DisplayName = "物料组归族：同步落库按映射补空缺产品族，人工已设归属不被覆盖（Doc/18 P1）")]
    public void Sync_AppliesFamilyFromItemGroup_OnlyWhenEmpty()
    {
        TestDb.NewDb();
        var family = new ProductFamily { FamilyCode = "PF-G1", FamilyName = "螺栓族", Enable = true };
        family.Insert();
        new ItemGroupMap { ItemGroup = "G01", ProductFamilyId = family.Id, Enable = true }.Insert();

        var service = new MasterDataSyncService();

        // 新料号：ItemGroup 命中映射，产品族自动归入
        service.SyncItemMasters(new List<ItemMasterSyncItem>
        {
            new() { ItemCode = "M300", ItemName = "螺栓", ItemGroup = "G01" }
        });
        var inserted = ItemMaster.FindByItemCode("M300");
        Assert.Equal("G01", inserted.ItemGroup);
        Assert.Equal(family.Id, inserted.ProductFamilyId);

        // 人工改归属（模拟后台手工设置到另一个族）后再次同步，人工归属不被覆盖
        var manual = ItemMaster.FindByItemCode("M300");
        manual.ProductFamilyId = 999;
        manual.Update();

        service.SyncItemMasters(new List<ItemMasterSyncItem>
        {
            new() { ItemCode = "M300", ItemName = "螺栓改名", ItemGroup = "G01" }
        });
        var after = ItemMaster.FindByItemCode("M300");
        Assert.Equal(999, after.ProductFamilyId);
        Assert.Equal("螺栓改名", after.ItemName);
    }

    [Fact(DisplayName = "物料组归族：未命中映射或映射停用时保持空缺，不挂默认族")]
    public void Sync_UnknownOrDisabledGroup_LeavesFamilyEmpty()
    {
        TestDb.NewDb();
        var family = new ProductFamily { FamilyCode = "PF-G2", FamilyName = "垫片族", Enable = true };
        family.Insert();
        new ItemGroupMap { ItemGroup = "G-OFF", ProductFamilyId = family.Id, Enable = false }.Insert();

        new MasterDataSyncService().SyncItemMasters(new List<ItemMasterSyncItem>
        {
            new() { ItemCode = "M301", ItemName = "无映射料", ItemGroup = "G-UNKNOWN" },
            new() { ItemCode = "M302", ItemName = "停用映射料", ItemGroup = "G-OFF" },
            new() { ItemCode = "M303", ItemName = "无物料组料" }
        });

        Assert.Equal(0, ItemMaster.FindByItemCode("M301").ProductFamilyId);
        Assert.Equal(0, ItemMaster.FindByItemCode("M302").ProductFamilyId);
        Assert.Equal(0, ItemMaster.FindByItemCode("M303").ProductFamilyId);
        Assert.Equal("G-UNKNOWN", ItemMaster.FindByItemCode("M301").ItemGroup);
        Assert.Null(ItemMaster.FindByItemCode("M303").ItemGroup);
    }

    [Fact(DisplayName = "物料组归族：重算只填空缺并给出未命中统计（Doc/18 P1 重算按钮）")]
    public void RecalculateItemFamilies_FillsEmptyOnly()
    {
        TestDb.NewDb();
        var family = new ProductFamily { FamilyCode = "PF-G3", FamilyName = "卡扣族", Enable = true };
        family.Insert();

        var service = new MasterDataSyncService();
        // 映射还没配好时同步 → 三条都只有物料组、产品族空缺
        service.SyncItemMasters(new List<ItemMasterSyncItem>
        {
            new() { ItemCode = "M310", ItemName = "待归料一", ItemGroup = "G03" },
            new() { ItemCode = "M311", ItemName = "待归料二", ItemGroup = "G03" },
            new() { ItemCode = "M312", ItemName = "无映射料", ItemGroup = "G99" }
        });

        // 配好映射后重算
        new ItemGroupMap { ItemGroup = "G03", ProductFamilyId = family.Id, Enable = true }.Insert();

        // 同步时映射还没配好 → 三条都空缺；配好后重算
        var result = service.RecalculateItemFamilies();
        Assert.Equal(3, result.Pending);
        Assert.Equal(2, result.Mapped);
        Assert.Equal(1, result.NoMap);
        Assert.Equal(family.Id, ItemMaster.FindByItemCode("M310").ProductFamilyId);
        Assert.Equal(family.Id, ItemMaster.FindByItemCode("M311").ProductFamilyId);
        Assert.Equal(0, ItemMaster.FindByItemCode("M312").ProductFamilyId);

        // 幂等：第二次重算不再产生新动作（已归属的不会被扫到）
        var again = service.RecalculateItemFamilies();
        Assert.Equal(1, again.Pending);
        Assert.Equal(0, again.Mapped);
        Assert.Equal(1, again.NoMap);
    }
}
