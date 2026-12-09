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
