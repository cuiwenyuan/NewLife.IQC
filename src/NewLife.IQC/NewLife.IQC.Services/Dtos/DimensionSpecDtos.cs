using System;
using System.Collections.Generic;

namespace NewLife.IQC.Services.Dtos;

/// <summary>可供复制的源料号摘要（带规格行数，供页面下拉）。</summary>
/// <remarks>2026-12-09 从 <c>Web/Dtos</c> 迁入（《22》D2）：由 <see cref="DimensionSpecQueryService"/> 产出，Web 只负责包进统一响应。</remarks>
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

/// <summary>产品分类摘要（就地补录面板「补产品分类」下拉）。</summary>
public class CategoryOptionDto
{
    /// <summary>分类 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>分类名称。</summary>
    public String Name { get; set; }

    /// <summary>默认测量模板（形如 PLAN-DIM v2；空 = 未配置）。</summary>
    public String DimensionPlanTitle { get; set; }
}

/// <summary>尺寸规格维护统计条（Doc/18 §4.3 轻量待办口径）。</summary>
public class DimensionSpecStatsDto
{
    /// <summary>已配产品分类的启用料号数。</summary>
    public Int32 WithCategory { get; set; }

    /// <summary>启用中的料号总数。</summary>
    public Int32 EnabledItems { get; set; }

    /// <summary>规格不全的料号数（配了产品分类、且其测量模板适用测量项数 &gt; 已有启用规格行数的料号）。</summary>
    public Int32 IncompleteItems { get; set; }
}

/// <summary>源料号搜索结果（当页 + 命中总数）。</summary>
/// <remarks><c>Total</c> 是关键字命中的全量条数，用于页面提示「共 N 个源料号」，与当页条数无关。</remarks>
public class DimensionSpecSourcePage
{
    /// <summary>当页源料号（最多 take 条）。</summary>
    public List<DimensionSpecSourceDto> Items { get; set; } = [];

    /// <summary>命中总数。</summary>
    public Int32 Total { get; set; }
}

/// <summary>料号页「尺寸规格」抽屉的一行（Doc/14 §7.1）。</summary>
/// <remarks>
/// 行集合 = 模板全量适用项 ∪ 已配规格行：模板内的行即使没配规格也要出现（检验员才知道该配什么），
/// 模板外已配行也保留（历史数据要能改，不能因为模板改版就彻底没了入口）。
/// </remarks>
public class DimensionSpecMaintenanceRowDto
{
    /// <summary>检验项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>检验项目名称。</summary>
    public String ItemName { get; set; }

    /// <summary>是否属于当前生效尺寸模板（false = 模板外历史行，不参与建单）。</summary>
    public Boolean InTemplate { get; set; }

    /// <summary>是否已配规格（false = 待录入，此时各数值字段为空）。</summary>
    public Boolean Configured { get; set; }

    /// <summary>规格是否启用（未配时无意义）。</summary>
    public Boolean Enable { get; set; }

    /// <summary>标准值。</summary>
    public Decimal? StdValue { get; set; }

    /// <summary>上偏差（未配时为空）。</summary>
    public Decimal? UpperDeviation { get; set; }

    /// <summary>下偏差。</summary>
    public Decimal? LowerDeviation { get; set; }

    /// <summary>上限（服务端按标准值 + 上偏差算好的快照；编辑以偏差为准）。</summary>
    public Decimal? UpperLimit { get; set; }

    /// <summary>下限。</summary>
    public Decimal? LowerLimit { get; set; }

    /// <summary>单位（未配时回落检具字典，可空）。</summary>
    public String Unit { get; set; }

    /// <summary>小数位数（未配时为空，由补录服务按 2 位兜底）。</summary>
    public Int32? DecimalPlaces { get; set; }

    /// <summary>检具（未配时取模板侧字典默认，作为预填提示）。</summary>
    public String Equipment { get; set; }

    /// <summary>参考值（可空）。</summary>
    public String ReferenceValue { get; set; }
}

/// <summary>料号页尺寸规格维护清单（Doc/14 §7.1）。</summary>
public class DimensionSpecMaintenanceDto
{
    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称。</summary>
    public String ItemName { get; set; }

    /// <summary>料号当前产品分类 Id（0=未分类）。</summary>
    public Int32 CategoryId { get; set; }

    /// <summary>实际生效的测量模板（形如 PLAN-DIM v2；空表示未配置）。</summary>
    public String DimensionPlanTitle { get; set; }

    /// <summary>是否未配尺寸模板（true 时列表只剩模板外历史行，抽屉只读）。</summary>
    public Boolean NoTemplate { get; set; }

    /// <summary>维护行（模板适用项在前，模板外历史行在后）。</summary>
    public List<DimensionSpecMaintenanceRowDto> Rows { get; set; } = [];
}
