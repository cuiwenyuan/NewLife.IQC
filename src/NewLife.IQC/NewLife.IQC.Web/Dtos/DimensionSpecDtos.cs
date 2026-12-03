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

/// <summary>就地补录请求（Doc/26 P2，检验录入页尺寸区「补录规格」面板）。</summary>
public class DimensionSpecQuickDto
{
    /// <summary>料号（必填）。</summary>
    public String ItemCode { get; set; }

    /// <summary>归入规格族 Id（&gt;0 且料号未归属时写入；0=不改）。</summary>
    public Int32 SpecFamilyId { get; set; }

    /// <summary>规格行集合（一次补齐该料号全部缺规格测量项）。</summary>
    public List<DimensionSpecQuickRowDto> Rows { get; set; } = [];
}

/// <summary>就地补录的单条规格行。</summary>
public class DimensionSpecQuickRowDto
{
    /// <summary>检验项目编码（必填）。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>标准值（必填，来自图纸）。</summary>
    public Decimal? StdValue { get; set; }

    /// <summary>上偏差（与 UpperLimit 二选一）。</summary>
    public Decimal? UpperDeviation { get; set; }

    /// <summary>下偏差（与 LowerLimit 二选一）。</summary>
    public Decimal? LowerDeviation { get; set; }

    /// <summary>上限（与 UpperDeviation 二选一）。</summary>
    public Decimal? UpperLimit { get; set; }

    /// <summary>下限（与 LowerDeviation 二选一）。</summary>
    public Decimal? LowerLimit { get; set; }

    /// <summary>单位（缺省沿用字典/原值，新行默认 mm）。</summary>
    public String Unit { get; set; }

    /// <summary>小数位数（缺省 2）。</summary>
    public Int32? DecimalPlaces { get; set; }

    /// <summary>检具（空则回落字典默认）。</summary>
    public String Equipment { get; set; }

    /// <summary>参考值（可空）。</summary>
    public String ReferenceValue { get; set; }
}

/// <summary>就地补录结果。</summary>
public class DimensionSpecQuickResultDto
{
    /// <summary>是否成功（任一行校验失败则整批未落库）。</summary>
    public Boolean Success { get; set; }

    /// <summary>结果描述。</summary>
    public String Message { get; set; }

    /// <summary>新建行数。</summary>
    public Int32 Inserted { get; set; }

    /// <summary>更新行数。</summary>
    public Int32 Updated { get; set; }

    /// <summary>本次是否绑定了规格族。</summary>
    public Boolean SpecFamilyBound { get; set; }

    /// <summary>校验错误（非空表示整批未落库）。</summary>
    public List<String> Errors { get; set; } = [];
}

/// <summary>规格族摘要（就地补录面板「归入规格族」下拉）。</summary>
public class SpecFamilyOptionDto
{
    /// <summary>规格族 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>规格族编码。</summary>
    public String FamilyCode { get; set; }

    /// <summary>规格族名称。</summary>
    public String FamilyName { get; set; }

    /// <summary>默认测量模板（形如 PLAN-DIM v2；空 = 未配置）。</summary>
    public String DimensionPlanTitle { get; set; }
}

/// <summary>同规格族参考规格行（Doc/26 P3，作参照不作默认）。</summary>
public class DimensionSpecFamilyRowDto
{
    /// <summary>来源料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>来源料号名称。</summary>
    public String ItemName { get; set; }

    /// <summary>检验项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>项目名称。</summary>
    public String InspectItemName { get; set; }

    /// <summary>标准值。</summary>
    public Decimal StdValue { get; set; }

    /// <summary>上限。</summary>
    public Decimal UpperLimit { get; set; }

    /// <summary>下限。</summary>
    public Decimal LowerLimit { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>检具。</summary>
    public String Equipment { get; set; }
}

/// <summary>尺寸规格维护统计条（Doc/26 §4.3 轻量待办口径）。</summary>
public class DimensionSpecStatsDto
{
    /// <summary>已归规格族的启用料号数。</summary>
    public Int32 WithSpecFamily { get; set; }

    /// <summary>启用中的料号总数。</summary>
    public Int32 EnabledItems { get; set; }

    /// <summary>规格不全的料号数（归了规格族、且其测量模板适用测量项数 &gt; 已有启用规格行数的料号）。</summary>
    public Int32 IncompleteItems { get; set; }
}
