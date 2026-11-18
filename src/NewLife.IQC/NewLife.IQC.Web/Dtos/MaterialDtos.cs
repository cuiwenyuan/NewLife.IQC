using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 物料主数据摘要，对应 Doc/04 端点 <c>GET /api/materials</c>。
/// 供前端物料下拉选择，替换骨架期的 Mock（见 Doc/09 契约调整 P1-1）。
/// </summary>
public class MaterialDto
{
    /// <summary>物料编码（自然键）。</summary>
    public String MaterialCode { get; set; }

    /// <summary>物料名称。</summary>
    public String MaterialName { get; set; }

    /// <summary>规格。</summary>
    public String Specification { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>默认供应商编码。</summary>
    public String DefaultSupplierCode { get; set; }

    /// <summary>默认供应商名称（来自 <see cref="NewLife.IQC.Entities.Supplier"/>，可能为空）。</summary>
    public String DefaultSupplierName { get; set; }

    /// <summary>是否启用（停用后不再出现在新建单的下拉与默认方案匹配里）。</summary>
    public Boolean Enable { get; set; }
}
