using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>
/// 统计分析：按时间 / 供应商 / 物料的批次合格率趋势（对应 Doc/12 P1-4，FR-10）。
/// </summary>
/// <remarks>
/// <para><b>统计口径（写进页面说明，避免各部门自算一套）</b>：</para>
/// <list type="bullet">
/// <item>统计对象是<b>检验单（批次）</b>，不是件数；一个 RC 行的一次检验记 1 批。</item>
/// <item>只统计<b>已出结论</b>的批次：<c>Disposition ∈ {Accept, Reject, Concession}</c>。
/// 待检 / 检验中 / 草稿 / 已作废不进分母，否则「今天刚推来的单子」会把合格率压低。</item>
/// <item><b>合格率 = Accept ÷ (Accept + Reject + Concession)</b>；<b>特采（Concession）计入不合格</b>
/// （让步接收本质是不符合项被有条件放行），但单独列出，不让它藏进拒收里。</item>
/// <item>时间轴按检验单<b>创建时间</b>归期，与查询页的日期筛选同口径。</item>
/// </list>
/// <para>
/// 实现上先把区间内的检验单一次取出（内部系统单量级为千级，SQL Server 上一条索引范围扫），
/// 再在内存里分组，避免为每个维度写一套 SQL；主数据名称一次性取字典，不做逐行查询。
/// </para>
/// </remarks>
public class StatisticsService
{
    #region 常量
    /// <summary>按天聚合。</summary>
    public const String DimensionDay = "day";

    /// <summary>按周聚合（周一起）。</summary>
    public const String DimensionWeek = "week";

    /// <summary>按月聚合。</summary>
    public const String DimensionMonth = "month";

    /// <summary>合格（接受）。</summary>
    public const String DispositionAccept = "Accept";

    /// <summary>不合格（拒收）。</summary>
    public const String DispositionReject = "Reject";

    /// <summary>让步接收（计入不合格，单列）。</summary>
    public const String DispositionConcession = "Concession";

    /// <summary>默认统计天数（近 30 天）。</summary>
    public const Int32 DefaultDays = 30;
    #endregion

    #region 主入口
    /// <summary>
    /// 生成统计概览：总体指标 + 时间趋势 + 供应商 TopN + 物料 TopN。
    /// </summary>
    /// <param name="from">起始日期（含，按天归一）。</param>
    /// <param name="to">截止日期（含）。</param>
    /// <param name="dimension">时间维度：day / week / month，非法值按 day 处理。</param>
    /// <param name="top">排行榜条数（按批次数倒序，1~50，默认 10）。</param>
    /// <returns>统计概览。</returns>
    public StatsOverview GetOverview(DateTime from, DateTime to, String dimension, Int32 top = 10)
    {
        var start = from.Date;
        var end = to.Date;
        if (end < start) (start, end) = (end, start);        // 起止写反就互换，不让页面白屏

        var dim = NormalizeDimension(dimension);
        var take = top <= 0 ? 10 : Math.Min(top, 50);

        // 一次取区间内的单（排除作废），后续全部在内存分组
        var orders = InspectionOrder.FindAll(InspectionOrder._.CreateTime >= start
            & InspectionOrder._.CreateTime < end.AddDays(1)
            & InspectionOrder._.Status != "Voided");

        // 只保留已出结论的批次
        var judged = orders
            .Where(e => e.Disposition == DispositionAccept
                        || e.Disposition == DispositionReject
                        || e.Disposition == DispositionConcession)
            .ToList();

        var supplierNames = LoadSupplierNames();
        var itemNames = LoadItemNames();

        return new StatsOverview
        {
            DateFrom = start,
            DateTo = end,
            Dimension = dim,
            Summary = BuildSummary(judged, orders.Count),
            Trend = BuildTrend(judged, start, end, dim),
            BySupplier = BuildRank(judged, e => e.SupplierCode, code => supplierNames.GetValueOrDefault(code), take),
            ByItem = BuildRank(judged, e => e.ItemCode, code => itemNames.GetValueOrDefault(code), take)
        };
    }
    #endregion

    #region 分组
    /// <summary>总体指标（分母只含已出结论批次）。</summary>
    private static StatsSummary BuildSummary(IList<InspectionOrder> judged, Int32 totalInRange)
    {
        var accept = judged.Count(e => e.Disposition == DispositionAccept);
        var reject = judged.Count(e => e.Disposition == DispositionReject);
        var concession = judged.Count(e => e.Disposition == DispositionConcession);
        var denominator = accept + reject + concession;

        return new StatsSummary
        {
            Total = totalInRange,
            Judged = denominator,
            Accept = accept,
            Reject = reject,
            Concession = concession,
            AcceptRate = Rate(accept, denominator),
            RejectRate = Rate(reject + concession, denominator),
            Recheck = judged.Count(e => e.InspectCount > 1)
        };
    }

    /// <summary>时间趋势：把区间切成完整的日/周/月桶，没有数据的桶补 0（折线不能断）。</summary>
    private static IList<TrendPoint> BuildTrend(IList<InspectionOrder> judged, DateTime start, DateTime end, String dimension)
    {
        var groups = judged.GroupBy(e => PeriodKey(e.CreateTime, dimension))
            .ToDictionary(g => g.Key, g => g.ToList());

        var points = new List<TrendPoint>();
        foreach (var key in PeriodKeys(start, end, dimension))
        {
            var bucket = groups.TryGetValue(key, out var list) ? list : [];
            var accept = bucket.Count(e => e.Disposition == DispositionAccept);
            var reject = bucket.Count(e => e.Disposition == DispositionReject);
            var concession = bucket.Count(e => e.Disposition == DispositionConcession);
            var denominator = accept + reject + concession;

            points.Add(new TrendPoint
            {
                Period = key,
                Total = bucket.Count,
                Accept = accept,
                Reject = reject,
                Concession = concession,
                AcceptRate = Rate(accept, denominator)
            });
        }

        return points;
    }

    /// <summary>供应商 / 物料排行榜：按批次数倒序，同数按合格率升序（先暴露差的）。</summary>
    private static IList<RankItem> BuildRank(IList<InspectionOrder> judged, Func<InspectionOrder, String> selector,
        Func<String, String> nameOf, Int32 take)
    {
        return judged
            .Where(e => !selector(e).IsNullOrEmpty())
            .GroupBy(selector)
            .Select(g =>
            {
                var accept = g.Count(e => e.Disposition == DispositionAccept);
                var reject = g.Count(e => e.Disposition == DispositionReject);
                var concession = g.Count(e => e.Disposition == DispositionConcession);
                var denominator = accept + reject + concession;
                return new RankItem
                {
                    Code = g.Key,
                    Name = nameOf(g.Key),
                    Total = g.Count(),
                    Accept = accept,
                    Reject = reject,
                    Concession = concession,
                    AcceptRate = Rate(accept, denominator)
                };
            })
            .OrderByDescending(e => e.Total)
            .ThenBy(e => e.AcceptRate)
            .Take(take)
            .ToList();
    }
    #endregion

    #region 辅助
    /// <summary>比率，保留 4 位小数；分母为 0 时返回 0（而不是 NaN/Infinity）。</summary>
    private static Double Rate(Int32 numerator, Int32 denominator)
        => denominator <= 0 ? 0d : Math.Round((Double)numerator / denominator, 4);

    /// <summary>归一化时间维度。</summary>
    private static String NormalizeDimension(String dimension) => dimension?.ToLower() switch
    {
        DimensionWeek => DimensionWeek,
        DimensionMonth => DimensionMonth,
        _ => DimensionDay
    };

    /// <summary>时间点归属的桶键：日 yyyy-MM-dd、周 yyyy-MM-dd（周一）、月 yyyy-MM。</summary>
    private static String PeriodKey(DateTime time, String dimension) => dimension switch
    {
        DimensionWeek => WorkbenchService.StartOfWeek(time).ToString("yyyy-MM-dd"),
        DimensionMonth => time.ToString("yyyy-MM"),
        _ => time.ToString("yyyy-MM-dd")
    };

    /// <summary>枚举区间内所有桶键（保证趋势图连续）。</summary>
    private static IList<String> PeriodKeys(DateTime start, DateTime end, String dimension)
    {
        var keys = new List<String>();
        switch (dimension)
        {
            case DimensionWeek:
                for (var t = WorkbenchService.StartOfWeek(start); t <= end; t = t.AddDays(7)) keys.Add(t.ToString("yyyy-MM-dd"));
                break;
            case DimensionMonth:
                for (var t = new DateTime(start.Year, start.Month, 1); t <= end; t = t.AddMonths(1)) keys.Add(t.ToString("yyyy-MM"));
                break;
            default:
                for (var t = start; t <= end; t = t.AddDays(1)) keys.Add(t.ToString("yyyy-MM-dd"));
                break;
        }

        return keys;
    }

    /// <summary>供应商编码 → 名称（一次取全量，避免逐行查库）。</summary>
    private static Dictionary<String, String> LoadSupplierNames()
        => Supplier.FindAll()
            .Where(e => !e.SupplierCode.IsNullOrEmpty())
            .GroupBy(e => e.SupplierCode)
            .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>料号 → 名称。</summary>
    private static Dictionary<String, String> LoadItemNames()
        => ItemMaster.FindAll()
            .Where(e => !e.ItemCode.IsNullOrEmpty())
            .GroupBy(e => e.ItemCode)
            .ToDictionary(g => g.Key, g => g.First().ItemName, StringComparer.OrdinalIgnoreCase);
    #endregion

    #region 结果类型
    /// <summary>统计概览。</summary>
    public class StatsOverview
    {
        /// <summary>统计起始日期。</summary>
        public DateTime DateFrom { get; set; }

        /// <summary>统计截止日期。</summary>
        public DateTime DateTo { get; set; }

        /// <summary>时间维度：day / week / month。</summary>
        public String Dimension { get; set; }

        /// <summary>总体指标。</summary>
        public StatsSummary Summary { get; set; }

        /// <summary>时间趋势（按桶补零）。</summary>
        public IList<TrendPoint> Trend { get; set; } = [];

        /// <summary>供应商排行（按批次数）。</summary>
        public IList<RankItem> BySupplier { get; set; } = [];

        /// <summary>物料排行（按批次数）。</summary>
        public IList<RankItem> ByItem { get; set; } = [];
    }

    /// <summary>总体指标。</summary>
    public class StatsSummary
    {
        /// <summary>区间内检验单总数（含未出结论，用于看总量）。</summary>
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

        /// <summary>复检批次（InspectCount &gt; 1）。</summary>
        public Int32 Recheck { get; set; }
    }

    /// <summary>趋势点。</summary>
    public class TrendPoint
    {
        /// <summary>桶键：yyyy-MM-dd（日/周起点）或 yyyy-MM（月）。</summary>
        public String Period { get; set; }

        /// <summary>该期批次数（含未出结论，用于柱状高度）。</summary>
        public Int32 Total { get; set; }

        /// <summary>接受。</summary>
        public Int32 Accept { get; set; }

        /// <summary>拒收。</summary>
        public Int32 Reject { get; set; }

        /// <summary>特采。</summary>
        public Int32 Concession { get; set; }

        /// <summary>该期合格率（0~1）。</summary>
        public Double AcceptRate { get; set; }
    }

    /// <summary>排行项（供应商 / 物料共用）。</summary>
    public class RankItem
    {
        /// <summary>编码（供应商编码 / 料号）。</summary>
        public String Code { get; set; }

        /// <summary>名称（主数据缺失时为空，页面回退显示编码）。</summary>
        public String Name { get; set; }

        /// <summary>批次数。</summary>
        public Int32 Total { get; set; }

        /// <summary>接受。</summary>
        public Int32 Accept { get; set; }

        /// <summary>拒收。</summary>
        public Int32 Reject { get; set; }

        /// <summary>特采。</summary>
        public Int32 Concession { get; set; }

        /// <summary>批次合格率（0~1）。</summary>
        public Double AcceptRate { get; set; }
    }
    #endregion
}
