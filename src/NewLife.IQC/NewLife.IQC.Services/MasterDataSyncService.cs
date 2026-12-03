using System;
using System.Collections.Generic;
using System.Data;
using NewLife.IQC.Entities;
using NewLife.IQC.Contracts;

namespace NewLife.IQC.Services;

/// <summary>
/// 主数据同步服务：外部系统推送的供应商 / 物料批量 Upsert（FR-09 API-02 / API-03）。
/// </summary>
/// <remarks>
/// 幂等策略：以自然键（SupplierCode / ItemCode）为准，存在则更新可同步字段，不存在则插入。
/// 保护边界：本地质量字段（物料规格之外的检验方案、默认供应商等）与供应商联系人（SupplierContact）不被同步覆盖，
/// 由 Cube 后台本地维护，避免外部 ERP 覆盖质量侧配置。
/// 一致性：整批写入包在同一数据库事务内，任一行失败整批回滚，不留下半批次数据。
/// </remarks>
public class MasterDataSyncService
{
    /// <summary>批量同步供应商主数据。</summary>
    /// <param name="items">供应商同步行集合。</param>
    /// <returns>同步统计与逐条明细。</returns>
    /// <remarks>无效行（编码为空）计入 Skipped 并继续，不触发回滚；数据库写入异常整批回滚。</remarks>
    public MasterDataSyncResult SyncSuppliers(IEnumerable<SupplierSyncItem> items)
    {
        var result = new MasterDataSyncResult();
        if (items == null) return result;

        var dal = Supplier.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            foreach (var item in items)
            {
                if (item == null || String.IsNullOrWhiteSpace(item.SupplierCode))
                {
                    result.Skipped++;
                    result.Items.Add(new SyncItemResult { Code = item?.SupplierCode, Action = "Skip", Message = "供应商编码为空" });
                    continue;
                }

                var code = item.SupplierCode.Trim();
                var existing = Supplier.FindBySupplierCode(code);
                if (existing == null)
                {
                    new Supplier
                    {
                        SupplierCode = code,
                        Name = item.Name ?? code,
                        EnglishName = item.EnglishName,
                        ShortName = item.ShortName,
                        Enable = item.IsActive ?? true
                    }.Insert();
                    result.Inserted++;
                    result.Items.Add(new SyncItemResult { Code = code, Action = "Insert" });
                }
                else
                {
                    existing.Name = item.Name ?? existing.Name;
                    existing.EnglishName = item.EnglishName ?? existing.EnglishName;
                    existing.ShortName = item.ShortName ?? existing.ShortName;
                    // ERP 的 isActive 是外部字段，映射到本地启停标志 Enable（Doc/03 §1.2）
                    if (item.IsActive.HasValue) existing.Enable = item.IsActive.Value;
                    existing.Update();
                    result.Updated++;
                    result.Items.Add(new SyncItemResult { Code = code, Action = "Update" });
                }
            }

            dal.Commit();
        }
        catch
        {
            dal.Rollback();
            throw;
        }

        return result;
    }

    /// <summary>批量同步物料主数据。仅同步 ERP 侧字段，不覆盖本地质量字段。</summary>
    /// <param name="items">物料同步行集合。</param>
    /// <returns>同步统计与逐条明细。</returns>
    /// <remarks>DefaultSupplierCode 等本地质量字段不在同步范围（需求 FR-09 API-03 约定）；数据库写入异常整批回滚。</remarks>
    public MasterDataSyncResult SyncItemMasters(IEnumerable<ItemMasterSyncItem> items)
    {
        var result = new MasterDataSyncResult();
        if (items == null) return result;

        var dal = ItemMaster.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            foreach (var item in items)
            {
                if (item == null || String.IsNullOrWhiteSpace(item.ItemCode))
                {
                    result.Skipped++;
                    result.Items.Add(new SyncItemResult { Code = item?.ItemCode, Action = "Skip", Message = "物料编码为空" });
                    continue;
                }

                var code = item.ItemCode.Trim();
                var existing = ItemMaster.FindByItemCode(code);
                if (existing == null)
                {
                    var entity = new ItemMaster
                    {
                        ItemCode = code,
                        ItemName = item.ItemName ?? code,
                        Specification = item.Specification,
                        Unit = item.Unit,
                        ItemGroup = item.ItemGroup,
                        Enable = item.IsActive ?? true
                    };
                    ApplyFamilyFromItemGroup(entity, item.ItemGroup);
                    entity.Insert();
                    result.Inserted++;
                    result.Items.Add(new SyncItemResult { Code = code, Action = "Insert" });
                }
                else
                {
                    existing.ItemName = item.ItemName ?? existing.ItemName;
                    existing.Specification = item.Specification ?? existing.Specification;
                    existing.Unit = item.Unit ?? existing.Unit;
                    // LN 物料组（Doc/26 P1）：ERP 侧字段随同步覆盖；产品族归属只填空缺
                    existing.ItemGroup = item.ItemGroup ?? existing.ItemGroup;
                    ApplyFamilyFromItemGroup(existing, existing.ItemGroup);
                    // ERP 的 isActive 是外部字段，映射到本地启停标志 Enable（Doc/03 §1.2）
                    if (item.IsActive.HasValue) existing.Enable = item.IsActive.Value;
                    existing.Update();
                    result.Updated++;
                    result.Items.Add(new SyncItemResult { Code = code, Action = "Update" });
                }
            }

            dal.Commit();
        }
        catch
        {
            dal.Rollback();
            throw;
        }

        return result;
    }

    /// <summary>按物料组映射表给空缺料号补产品族（Doc/26 P1）。</summary>
    /// <param name="entity">物料实体（落库前调用）。</param>
    /// <param name="itemGroup">LN 物料组编码。</param>
    /// <remarks>
    /// 归族语义（Doc/26 §3.2，2026-12-03 拍板）：**只填空缺、不覆盖人工**——
    /// 仅当料号当前 <see cref="ItemMaster.ProductFamilyId"/> 为 0（未归属）时写入映射的产品族；
    /// 未命中映射或映射停用时保持 0，不挂默认族（避免错检）。
    /// </remarks>
    private static void ApplyFamilyFromItemGroup(ItemMaster entity, String itemGroup)
    {
        if (entity == null || String.IsNullOrWhiteSpace(itemGroup)) return;
        if (entity.ProductFamilyId > 0) return;

        var map = ItemGroupMap.FindByItemGroup(itemGroup.Trim());
        if (map == null || !map.Enable || map.Deleted > 0) return;
        if (map.ProductFamilyId <= 0) return;

        entity.ProductFamilyId = map.ProductFamilyId;
    }

    /// <summary>重算物料归族：全量按物料组映射表补齐空缺产品族（Doc/26 P1「重算归族」按钮）。</summary>
    /// <returns>重算统计。</returns>
    /// <remarks>
    /// 语义与同步落库一致：只填 <c>ProductFamilyId = 0</c> 的空缺料号，人工已设归属不被覆盖；
    /// 存量几千料号靠 ERP 重推物料主数据（带 ItemGroup）+ 本方法即可归完，无需 Excel 导入。
    /// 逐条 <c>Update</c> 不包事务：几千行单事务锁表时间过长，且本操作天然幂等、可重复执行。
    /// </remarks>
    public ItemFamilyRecalcResult RecalculateItemFamilies()
    {
        var result = new ItemFamilyRecalcResult();

        // 只扫有物料组且族归属为空缺的料号（ItemGroup 列无索引，全表扫一次可接受；重算是低频管理动作）
        var pending = ItemMaster.FindAllPendingFamilyRecalc();
        result.Pending = pending.Count;

        foreach (var entity in pending)
        {
            var map = ItemGroupMap.FindByItemGroup(entity.ItemGroup);
            if (map == null || !map.Enable || map.Deleted > 0 || map.ProductFamilyId <= 0)
            {
                result.NoMap++;
                continue;
            }

            entity.ProductFamilyId = map.ProductFamilyId;
            entity.Update();
            result.Mapped++;
        }

        return result;
    }
}

/// <summary>物料归族重算统计（Doc/26 P1）。</summary>
public class ItemFamilyRecalcResult
{
    /// <summary>扫到的空缺料号数（有物料组且产品族=0）。</summary>
    public Int32 Pending { get; set; }

    /// <summary>本次成功归族数。</summary>
    public Int32 Mapped { get; set; }

    /// <summary>未命中映射（或映射停用）的料号数，待补映射后再次重算。</summary>
    public Int32 NoMap { get; set; }
}
