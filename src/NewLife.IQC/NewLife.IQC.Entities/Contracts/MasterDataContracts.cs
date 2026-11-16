using System;

namespace NewLife.IQC.Entities.Contracts;

/// <summary>供应商同步行（外部接口 API-02 输入契约）。</summary>
/// <remarks>
/// 放在实体工程而非 Service 工程：Service 需要引用该契约，若放在 Service 内部会导致
/// 契约与编排耦合、无法被 Web DTO 层复用；放在实体工程可保持 Services → Entities 的单向依赖。
/// </remarks>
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

    /// <summary>是否启用；为空时新建默认 true、更新保持原值。</summary>
    public Boolean? IsActive { get; set; }
}

/// <summary>物料同步行（外部接口 API-03 输入契约）。</summary>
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

    /// <summary>是否启用；为空时新建默认 true、更新保持原值。</summary>
    public Boolean? IsActive { get; set; }
}
