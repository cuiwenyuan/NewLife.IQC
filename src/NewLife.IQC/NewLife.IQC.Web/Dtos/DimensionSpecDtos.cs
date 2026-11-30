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

/// <summary>可供复制的源料号摘要（带规格行数，供页面下拉）。</summary>
public class DimensionSpecSourceDto
{
    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称。</summary>
    public String ItemName { get; set; }

    /// <summary>已有规格行数。</summary>
    public Int32 SpecCount { get; set; }

    /// <summary>实际生效的测量模板（编码 v版本）；空表示未配置。</summary>
    public String DimensionPlanTitle { get; set; }
}

/// <summary>源料号的一条规格行（页面勾选复制项目用）。</summary>
public class DimensionSpecSourceRowDto
{
    /// <summary>检验项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>检验项目名称。</summary>
    public String ItemName { get; set; }

    /// <summary>标准值。</summary>
    public Decimal StdValue { get; set; }

    /// <summary>上限。</summary>
    public Decimal UpperLimit { get; set; }

    /// <summary>下限。</summary>
    public Decimal LowerLimit { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>是否启用。</summary>
    public Boolean Enable { get; set; }
}

/// <summary>「从料号复制」请求体。</summary>
public class DimensionSpecCopyDto
{
    /// <summary>源料号。</summary>
    public String SourceItemCode { get; set; }

    /// <summary>目标料号文本（逗号/分号/空格/换行分隔）。</summary>
    public String TargetItemCodes { get; set; }

    /// <summary>勾选的项目编码；空表示全部。</summary>
    public List<String> InspectItemCodes { get; set; } = [];

    /// <summary>已有规格冲突策略：Overwrite / Skip / Error。</summary>
    public String Strategy { get; set; } = "Overwrite";

    /// <summary>是否连带把源料号的测量模板写到目标例外槽位。</summary>
    public Boolean CopyDimensionPlan { get; set; }
}

/// <summary>「从料号复制」结果（页面直接展示）。</summary>
public class DimensionSpecCopyResultDto
{
    /// <summary>是否成功。</summary>
    public Boolean Success { get; set; }

    /// <summary>结果描述。</summary>
    public String Message { get; set; }

    /// <summary>新建行数。</summary>
    public Int32 Inserted { get; set; }

    /// <summary>覆盖行数。</summary>
    public Int32 Updated { get; set; }

    /// <summary>跳过行数。</summary>
    public Int32 Skipped { get; set; }

    /// <summary>连带设置测量模板的目标料号数。</summary>
    public Int32 PlanBound { get; set; }

    /// <summary>失败原因。</summary>
    public List<String> Errors { get; set; } = [];
}
