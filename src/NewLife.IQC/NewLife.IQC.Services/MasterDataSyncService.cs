using System;
using System.Collections.Generic;
using System.Data;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services;

/// <summary>
/// 主数据同步服务：外部系统推送的供应商 / 物料批量 Upsert（FR-09 API-02 / API-03）。
/// </summary>
/// <remarks>
/// 幂等策略：以自然键（SupplierCode / MaterialCode）为准，存在则更新可同步字段，不存在则插入。
/// 保护边界：本地质量字段（物料规格之外的检验方案、默认供应商等）与供应商联系人（SupplierContact）不被同步覆盖，
/// 由 Cube 后台本地维护，避免外部 ERP 覆盖质量侧配置。
/// 一致性：整批写入包在同一数据库事务内，任一行失败整批回滚，不留下半批次数据。
/// </remarks>
public class MasterDataSyncService
{
    /// <summary>批量 Upsert 结果。</summary>
    public class SyncResult
    {
        /// <summary>新增条数。</summary>
        public Int32 Inserted { get; set; }

        /// <summary>更新条数。</summary>
        public Int32 Updated { get; set; }

        /// <summary>跳过条数（缺主键等无效行）。</summary>
        public Int32 Skipped { get; set; }

        /// <summary>逐条明细（编码 + 动作）。</summary>
        public IList<SyncItemResult> Items { get; set; } = new List<SyncItemResult>();
    }

    /// <summary>单条同步明细。</summary>
    public class SyncItemResult
    {
        /// <summary>自然键（供应商编码 / 物料编码）。</summary>
        public String Code { get; set; }

        /// <summary>动作：Insert / Update / Skip。</summary>
        public String Action { get; set; }

        /// <summary>说明（跳过原因等）。</summary>
        public String Message { get; set; }
    }

    /// <summary>批量同步供应商主数据。</summary>
    /// <param name="items">供应商同步行集合。</param>
    /// <returns>同步统计与逐条明细。</returns>
    /// <remarks>无效行（编码为空）计入 Skipped 并继续，不触发回滚；数据库写入异常整批回滚。</remarks>
    public SyncResult SyncSuppliers(IEnumerable<SupplierSyncItem> items)
    {
        var result = new SyncResult();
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
    public SyncResult SyncMaterials(IEnumerable<MaterialSyncItem> items)
    {
        var result = new SyncResult();
        if (items == null) return result;

        var dal = Material.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            foreach (var item in items)
            {
                if (item == null || String.IsNullOrWhiteSpace(item.MaterialCode))
                {
                    result.Skipped++;
                    result.Items.Add(new SyncItemResult { Code = item?.MaterialCode, Action = "Skip", Message = "物料编码为空" });
                    continue;
                }

                var code = item.MaterialCode.Trim();
                var existing = Material.FindByMaterialCode(code);
                if (existing == null)
                {
                    new Material
                    {
                        MaterialCode = code,
                        MaterialName = item.MaterialName ?? code,
                        Specification = item.Specification,
                        Unit = item.Unit,
                        Enable = item.IsActive ?? true
                    }.Insert();
                    result.Inserted++;
                    result.Items.Add(new SyncItemResult { Code = code, Action = "Insert" });
                }
                else
                {
                    existing.MaterialName = item.MaterialName ?? existing.MaterialName;
                    existing.Specification = item.Specification ?? existing.Specification;
                    existing.Unit = item.Unit ?? existing.Unit;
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
}
