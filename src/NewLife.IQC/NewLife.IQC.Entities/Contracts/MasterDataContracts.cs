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

    /// <summary>ERP 侧的启用状态；为空时新建默认 true、更新保持原值。</summary>
    /// <remarks>
    /// 这是**外部系统字段**，契约名固定为 <c>isActive</c>，不随本地字段改名。
    /// 同步时由 <c>MasterDataSyncService</c> 映射到本地的启停标志 <c>Enable</c>（见 Doc/03 §1.2），
    /// 二者语义相邻但来源不同：ERP 停用是上游决定，本地停用是本公司管理动作。
    /// </remarks>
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

    /// <summary>ERP 侧的启用状态；为空时新建默认 true、更新保持原值。</summary>
    /// <remarks>
    /// 这是**外部系统字段**，契约名固定为 <c>isActive</c>，不随本地字段改名。
    /// 同步时由 <c>MasterDataSyncService</c> 映射到本地的启停标志 <c>Enable</c>（见 Doc/03 §1.2），
    /// 二者语义相邻但来源不同：ERP 停用是上游决定，本地停用是本公司管理动作。
    /// </remarks>
    public Boolean? IsActive { get; set; }
}
