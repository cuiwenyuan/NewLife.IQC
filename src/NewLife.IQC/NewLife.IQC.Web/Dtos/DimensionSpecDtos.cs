using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>尺寸规格 Excel 导入结果（页面直接展示）。</summary>
public class DimensionSpecImportResultDto
{
    /// <summary>是否成功落库。</summary>
    public Boolean Success { get; set; }

    /// <summary>数据行数。</summary>
    public Int32 TotalRows { get; set; }

    /// <summary>新建行数。</summary>
    public Int32 Inserted { get; set; }

    /// <summary>更新行数。</summary>
    public Int32 Updated { get; set; }

    /// <summary>结果描述。</summary>
    public String Message { get; set; }

    /// <summary>被拒绝的行；非空时整批未落库。</summary>
    public List<DimensionSpecImportErrorDto> Errors { get; set; } = [];
}

/// <summary>被拒绝的一行。</summary>
public class DimensionSpecImportErrorDto
{
    /// <summary>Excel 物理行号。</summary>
    public Int32 RowNo { get; set; }

    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>检验项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>拒绝原因。</summary>
    public String Message { get; set; }
}
