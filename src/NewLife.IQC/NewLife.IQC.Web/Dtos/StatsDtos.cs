using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>工作台汇总（对应 <c>GET /api/workbench/summary</c>）。</summary>
/// <remarks>卡片数字与 Do/04 §4.1 对齐，另补草稿数；判定口径见 <see cref="NewLife.IQC.Services.WorkbenchService"/>。</remarks>
public class WorkbenchSummaryDto
{
    /// <summary>待检（已建单未开始录入）。</summary>
    public Int32 Pending { get; set; }

    /// <summary>检验中。</summary>
    public Int32 InProgress { get; set; }

    /// <summary>草稿（可续录）。</summary>
    public Int32 Draft { get; set; }

    /// <summary>待审核。</summary>
    public Int32 Review { get; set; }

    /// <summary>本周不合格（拒收口径，周一为起点）。</summary>
    public Int32 WeekReject { get; set; }

    /// <summary>待发送报告（已完成且未发送成功）。</summary>
    public Int32 UnsentReport { get; set; }

    /// <summary>服务端时间（页面显示「数据截至」，避免前端时钟偏差）。</summary>
    public String ServerTime { get; set; }
}

/// <summary>统计概览（对应 <c>GET /api/stats/overview</c>）。</summary>
public class StatsOverviewDto
{
    /// <summary>统计起始日期 yyyy-MM-dd（含）。</summary>
    public String DateFrom { get; set; }

    /// <summary>统计截止日期 yyyy-MM-dd（含）。</summary>
    public String DateTo { get; set; }

    /// <summary>时间维度：day / week / month。</summary>
    public String Dimension { get; set; }

    /// <summary>总体指标。</summary>
    public StatsSummaryDto Summary { get; set; }

    /// <summary>时间趋势（空档已补 0）。</summary>
    public List<TrendPointDto> Trend { get; set; } = [];

    /// <summary>供应商排行。</summary>
    public List<RankItemDto> BySupplier { get; set; } = [];

    /// <summary>物料排行。</summary>
    public List<RankItemDto> ByItem { get; set; } = [];
}

/// <summary>总体指标。</summary>
public class StatsSummaryDto
{
    /// <summary>区间内检验单总数（含未出结论）。</summary>
    public Int32 Total { get; set; }

    /// <summary>已出结论批次数（合格率分母）。</summary>
    public Int32 Judged { get; set; }

    /// <summary>接受批次。</summary>
    public Int32 Accept { get; set; }

    /// <summary>拒收批次。</summary>
    public Int32 Reject { get; set; }

    /// <summary>让步接收批次。</summary>
    public Int32 Concession { get; set; }

    /// <summary>批次合格率（0~1）。</summary>
    public Double AcceptRate { get; set; }

    /// <summary>不合格率（拒收 + 特采，0~1）。</summary>
    public Double RejectRate { get; set; }

    /// <summary>复检批次。</summary>
    public Int32 Recheck { get; set; }
}

/// <summary>趋势点。</summary>
public class TrendPointDto
{
    /// <summary>桶键：yyyy-MM-dd 或 yyyy-MM。</summary>
    public String Period { get; set; }

    /// <summary>批次数。</summary>
    public Int32 Total { get; set; }

    /// <summary>接受。</summary>
    public Int32 Accept { get; set; }

    /// <summary>拒收。</summary>
    public Int32 Reject { get; set; }

    /// <summary>特采。</summary>
    public Int32 Concession { get; set; }

    /// <summary>合格率（0~1）。</summary>
    public Double AcceptRate { get; set; }
}

/// <summary>排行项（供应商 / 物料）。</summary>
public class RankItemDto
{
    /// <summary>编码。</summary>
    public String Code { get; set; }

    /// <summary>名称（主数据缺失时为空）。</summary>
    public String Name { get; set; }

    /// <summary>批次数。</summary>
    public Int32 Total { get; set; }

    /// <summary>接受。</summary>
    public Int32 Accept { get; set; }

    /// <summary>拒收。</summary>
    public Int32 Reject { get; set; }

    /// <summary>让步接收。</summary>
    public Int32 Concession { get; set; }

    /// <summary>合格率（0~1）。</summary>
    public Double AcceptRate { get; set; }
}

/// <summary>
/// 缺陷分析结果（GET /api/stats/defect-pareto，Doc/07 C-11）。
/// </summary>
public class DefectAnalysisDto
{
    /// <summary>统计起始日期 yyyy-MM-dd。</summary>
    public String DateFrom { get; set; }

    /// <summary>统计截止日期 yyyy-MM-dd。</summary>
    public String DateTo { get; set; }

    /// <summary>纳入统计的已出结论批次数。</summary>
    public Int32 JudgedOrders { get; set; }

    /// <summary>不合格件记录总数（含未分类）。</summary>
    public Int32 TotalDefects { get; set; }

    /// <summary>已选缺陷类型的记录数（Pareto 分母）。</summary>
    public Int32 CodedDefects { get; set; }

    /// <summary>未选缺陷类型的记录数。</summary>
    public Int32 UncodedDefects { get; set; }

    /// <summary>未分类占比（0~1）。</summary>
    public Double UncodedRate { get; set; }

    /// <summary>出现过的缺陷类型个数（截断前）。</summary>
    public Int32 DefectKinds { get; set; }

    /// <summary>缺陷类型 Pareto（降序，含单项与累计占比）。</summary>
    public List<DefectParetoItemDto> ByDefect { get; set; } = new List<DefectParetoItemDto>();

    /// <summary>按归属类别分布。</summary>
    public List<DefectCategoryStatDto> ByCategory { get; set; } = new List<DefectCategoryStatDto>();

    /// <summary>关键项不合格 Top N。</summary>
    public List<KeyItemFailStatDto> KeyItemFails { get; set; } = new List<KeyItemFailStatDto>();
}

/// <summary>缺陷类型 Pareto 项。</summary>
public class DefectParetoItemDto
{
    /// <summary>缺陷编码。</summary>
    public String DefectCode { get; set; }

    /// <summary>缺陷名称。</summary>
    public String DefectName { get; set; }

    /// <summary>归属类别。</summary>
    public String Category { get; set; }

    /// <summary>不合格件记录数。</summary>
    public Int32 Count { get; set; }

    /// <summary>占已分类总数的比例（0~1）。</summary>
    public Double Share { get; set; }

    /// <summary>累计占比（0~1）。</summary>
    public Double CumulativeShare { get; set; }
}

/// <summary>缺陷归属类别分布项。</summary>
public class DefectCategoryStatDto
{
    /// <summary>类别编码（Unknown 表示字典缺失）。</summary>
    public String Category { get; set; }

    /// <summary>记录数。</summary>
    public Int32 Count { get; set; }
}

/// <summary>关键项不合格统计项。</summary>
public class KeyItemFailStatDto
{
    /// <summary>项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>项目名称。</summary>
    public String ItemName { get; set; }

    /// <summary>涉及批次数（去重）。</summary>
    public Int32 FailOrders { get; set; }

    /// <summary>不合格项次数。</summary>
    public Int32 FailItems { get; set; }

    /// <summary>关键项依据（最近一条非空）。</summary>
    public String Basis { get; set; }
}
