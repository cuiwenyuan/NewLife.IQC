using System;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 缺陷类型下拉项（<c>GET /api/defect-dict</c> 返回）。
/// </summary>
public class DefectDictItemDto
{
    /// <summary>缺陷编码（自然键，落 DefectRecord.DefectCode）。</summary>
    public String DefectCode { get; set; }

    /// <summary>缺陷名称（下拉显示文案）。</summary>
    public String DefectName { get; set; }

    /// <summary>归属类别：Visual/Dimension/Function/Material（下拉分组依据）。</summary>
    public String Category { get; set; }
}
