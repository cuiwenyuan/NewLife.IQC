using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>
/// 主数据同步服务：外部系统推送的供应商 / 物料批量 Upsert（FR-09 API-02 / API-03）。
/// </summary>
/// <remarks>
/// 幂等策略：以自然键（SupplierCode / MaterialCode）为准，存在则更新可同步字段，不存在则插入。
/// 保护边界：本地质量字段（物料规格之外的检验方案、默认供应商等）与供应商联系人（SupplierContact）不被同步覆盖，
/// 由 Cube 后台本地维护，避免外部 ERP 覆盖质量侧配置。
/// </remarks>
public class MasterDataSyncService
{
    /// <summary>批量 Upsert 结果。</summary>
    public class SyncResult<T>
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
    public SyncResult<Supplier> SyncSuppliers(IEnumerable<SupplierSyncItem> items)
    {
        var result = new SyncResult<Supplier>();
        if (items == null) return result;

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
                    IsActive = item.IsActive ?? true
                }.Insert();
                result.Inserted++;
                result.Items.Add(new SyncItemResult { Code = code, Action = "Insert" });
            }
            else
            {
                existing.Name = item.Name ?? existing.Name;
                existing.EnglishName = item.EnglishName ?? existing.EnglishName;
                existing.ShortName = item.ShortName ?? existing.ShortName;
                if (item.IsActive.HasValue) existing.IsActive = item.IsActive.Value;
                existing.UpdateTime = DateTime.Now;
                existing.Update();
                result.Updated++;
                result.Items.Add(new SyncItemResult { Code = code, Action = "Update" });
            }
        }

        return result;
    }

    /// <summary>批量同步物料主数据。仅同步 ERP 侧字段，不覆盖本地质量字段。</summary>
    /// <param name="items">物料同步行集合。</param>
    /// <returns>同步统计与逐条明细。</returns>
    /// <remarks>DefaultSupplierCode 等本地质量字段不在同步范围（需求 FR-09 API-03 约定）。</remarks>
    public SyncResult<Material> SyncMaterials(IEnumerable<MaterialSyncItem> items)
    {
        var result = new SyncResult<Material>();
        if (items == null) return result;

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
                    IsActive = item.IsActive ?? true
                }.Insert();
                result.Inserted++;
                result.Items.Add(new SyncItemResult { Code = code, Action = "Insert" });
            }
            else
            {
                existing.MaterialName = item.MaterialName ?? existing.MaterialName;
                existing.Specification = item.Specification ?? existing.Specification;
                existing.Unit = item.Unit ?? existing.Unit;
                if (item.IsActive.HasValue) existing.IsActive = item.IsActive.Value;
                existing.UpdateTime = DateTime.Now;
                existing.Update();
                result.Updated++;
                result.Items.Add(new SyncItemResult { Code = code, Action = "Update" });
            }
        }

        return result;
    }
}

/// <summary>供应商同步行（外部接口 DTO，独立于实体，避免外部字段变更影响实体）。</summary>
public class SupplierSyncItem
{
    /// <summary>供应商编码（自然键，必填）。</summary>
    public String SupplierCode { get; set; }
    /// <summary>供应商名称。</summary>
    public String Name { get; set; }
    /// <summary>英文名。</summary>
    public String EnglishName { get; set; }
    /// <summary>简称。</summary>
    public String ShortName { get; set; }
    /// <summary>是否启用；为空新建时默认 true。</summary>
    public Boolean? IsActive { get; set; }
}

/// <summary>物料同步行（外部接口 DTO）。</summary>
public class MaterialSyncItem
{
    /// <summary>物料编码（自然键，必填）。</summary>
    public String MaterialCode { get; set; }
    /// <summary>物料名称。</summary>
    public String MaterialName { get; set; }
    /// <summary>规格。</summary>
    public String Specification { get; set; }
    /// <summary>单位。</summary>
    public String Unit { get; set; }
    /// <summary>是否启用；为空新建时默认 true。</summary>
    public Boolean? IsActive { get; set; }
}
