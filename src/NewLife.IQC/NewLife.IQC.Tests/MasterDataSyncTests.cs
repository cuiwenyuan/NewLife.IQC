using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Contracts;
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
        new Supplier { SupplierCode = "SUP2", Name = "供应商二", IsActive = true }.Insert();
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
    public void Material_Upsert_IsIdempotent()
    {
        TestDb.NewDb();
        var service = new MasterDataSyncService();

        service.SyncMaterials(new List<MaterialSyncItem>
        {
            new() { MaterialCode = "M100", MaterialName = "测试物料", Unit = "pcs" }
        });
        var second = service.SyncMaterials(new List<MaterialSyncItem>
        {
            new() { MaterialCode = "M100", MaterialName = "测试物料改名" }
        });

        Assert.Equal(1, second.Updated);
        var material = Material.FindByMaterialCode("M100");
        Assert.Equal("测试物料改名", material.MaterialName);
        Assert.Equal("pcs", material.Unit);
    }

    [Fact(DisplayName = "主数据同步：物料本地质量字段不被覆盖")]
    public void Material_LocalQualityFields_Protected()
    {
        TestDb.NewDb();
        new Material
        {
            MaterialCode = "M200",
            MaterialName = "本地物料",
            Specification = "本地规格",
            DefaultSupplierCode = "SUP-LOCAL",
            IsActive = true
        }.Insert();

        new MasterDataSyncService().SyncMaterials(new List<MaterialSyncItem>
        {
            new() { MaterialCode = "M200", MaterialName = "ERP物料", Specification = "ERP规格" }
        });

        var material = Material.FindByMaterialCode("M200");
        Assert.Equal("ERP物料", material.MaterialName);
        Assert.Equal("SUP-LOCAL", material.DefaultSupplierCode);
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
}
