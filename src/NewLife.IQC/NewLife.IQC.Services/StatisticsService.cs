using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>
/// 统计分析：按时间 / 供应商 / 物料的批次合格率趋势（对应 Doc/07 P1-4，FR-10）。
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
        var orders = InspectionOrder.Finder.FindAllInRange(start, end);

        // 只保留已出结论的批次
        var judged = orders
            .Where(e => e.Disposition == DispositionAccept
                        || e.Disposition == DispositionReject
                        || e.Disposition == DispositionConcession)
            .ToList();

        var supplierCodes = judged
            .Select(e => e.SupplierCode)
            .Where(code => !code.IsNullOrEmpty())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var itemCodes = judged
            .Select(e => e.ItemCode)
            .Where(code => !code.IsNullOrEmpty())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var supplierNames = LoadSupplierNames(supplierCodes);
        var itemNames = LoadItemNames(itemCodes);

        return new StatsOverview
        {
            DateFrom = start,
            DateTo = end,
            Dimension = dim,
            Summary = BuildSummary(judged, orders.Count),
            Trend = BuildTrend(orders, start, end, dim),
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
    /// <remarks>
    /// 入参是区间内全部非作废单：<c>Total</c> 含未出结论批次（柱高反映工作量），
    /// 而合格率分母仍只含 Accept/Reject/Concession，与 <see cref="BuildSummary"/> 同口径。
    /// </remarks>
    private static IList<TrendPoint> BuildTrend(IList<InspectionOrder> orders, DateTime start, DateTime end, String dimension)
    {
        var groups = orders.GroupBy(e => PeriodKey(e.CreateTime, dimension))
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

    /// <summary>供应商编码 → 名称（只按排行实际出现的编码分批 IN，不整表读取）。</summary>
    private static Dictionary<String, String> LoadSupplierNames(IList<String> codes)
    {
        var dic = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        if (codes == null || codes.Count == 0) return dic;

        foreach (var chunk in Chunk(codes.ToList(), BatchSize))
        {
            foreach (var e in Supplier.Finder.FindByCodes(chunk))
            {
                if (e.SupplierCode.IsNullOrEmpty() || dic.ContainsKey(e.SupplierCode)) continue;
                dic[e.SupplierCode] = e.Name;
            }
        }
        return dic;
    }

    /// <summary>料号 → 名称（只按排行实际出现的料号分批 IN，不整表读取）。</summary>
    private static Dictionary<String, String> LoadItemNames(IList<String> codes)
    {
        var dic = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        if (codes == null || codes.Count == 0) return dic;

        foreach (var chunk in Chunk(codes.ToList(), BatchSize))
        {
            foreach (var e in ItemMaster.Finder.FindByCodes(chunk))
            {
                if (e.ItemCode.IsNullOrEmpty() || dic.ContainsKey(e.ItemCode)) continue;
                dic[e.ItemCode] = e.ItemName;
            }
        }
        return dic;
    }
    #endregion

    #region 缺陷分析（C-11）
    /// <summary>单次 IN 查询的 Id 上限。SQL Server 参数上限 2100，留足余量。</summary>
    private const Int32 BatchSize = 800;

    /// <summary>
    /// 缺陷类型 Pareto + 关键项不合格 Top N（对应 Doc/07 C-11，依赖 C-2 的 <c>DefectRecord.DefectCode</c>）。
    /// </summary>
    /// <param name="from">起始日期（含，按天归一）。</param>
    /// <param name="to">截止日期（含）。</param>
    /// <param name="top">Pareto 条数上限（1~50，默认 10）；超出部分合并为「其他」由前端处理。</param>
    /// <returns>缺陷分析结果。</returns>
    /// <remarks>
    /// <para><b>与合格率口径对齐</b>：只统计<b>已出结论</b>批次的缺陷记录（接受/拒收/让步），按检验单创建时间归期。
    /// 未出结论的单即使已经录了不合格描述也不进统计——否则「今天刚录一半的单」会让 Pareto 频繁跳动。</para>
    /// <para><b>占比分母是「已分类数」而不是「全部不合格数」</b>：<c>DefectCode</c> 允许为空（现场常常只写字），
    /// 若把未分类也塞进分母，曲线永远到不了 100%，看图的人会以为「还有隐藏项」。所以单独给出
    /// <see cref="DefectAnalysis.TotalDefects"/> / <see cref="DefectAnalysis.UncodedDefects"/> / <see cref="DefectAnalysis.UncodedRate"/>，
    /// 未分类本身就是一个「数据质量」信号，页面提示检验员去补类型。</para>
    /// <para><b>计数单位是「不合格件记录」</b>：<c>DefectRecord</c> 唯一索引为 <c>OrderId+ItemId+PieceNo</c>，
    /// 一行 = 某个检验项的第某件出问题，因此同一批里 3 件划伤记 3 条，反映的是「问题件数」而非「问题批次数」。</para>
    /// </remarks>
    public DefectAnalysis GetDefectAnalysis(DateTime from, DateTime to, Int32 top = 10)
    {
        var start = from.Date;
        var end = to.Date;
        if (end < start) (start, end) = (end, start);        // 起止写反就互换，与 GetOverview 同口径

        var take = top <= 0 ? 10 : Math.Min(top, 50);

        // 1. 区间内已出结论的批次（口径与 GetOverview 完全一致）
        var judged = InspectionOrder.Finder.FindAllInRange(start, end)
            .Where(e => e.Disposition == DispositionAccept
                        || e.Disposition == DispositionReject
                        || e.Disposition == DispositionConcession)
            .ToList();

        var orderIds = judged.Select(e => e.Id).ToList();
        var result = new DefectAnalysis
        {
            DateFrom = start,
            DateTo = end,
            JudgedOrders = judged.Count
        };

        if (orderIds.Count == 0) return result;

        // 2. 缺陷记录（按 OrderId 分批 IN，避免参数上限）
        var defects = new List<DefectRecord>();
        foreach (var chunk in Chunk(orderIds, BatchSize))
            defects.AddRange(DefectRecord.Finder.FindAllByOrderIds(chunk));

        result.TotalDefects = defects.Count;
        result.UncodedDefects = defects.Count(e => e.DefectCode.IsNullOrEmpty());
        result.CodedDefects = result.TotalDefects - result.UncodedDefects;
        result.UncodedRate = Rate(result.UncodedDefects, result.TotalDefects);

        // 3. 缺陷类型 Pareto（名称取字典，字典已删/改名时回落到编码本身）
        var defectCodes = defects
            .Where(e => !e.DefectCode.IsNullOrEmpty())
            .Select(e => e.DefectCode)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var dict = LoadDefectNames(defectCodes);
        if (result.CodedDefects > 0)
        {
            var items = defects
                .Where(e => !e.DefectCode.IsNullOrEmpty())
                .GroupBy(e => e.DefectCode, StringComparer.OrdinalIgnoreCase)
                .Select(g =>
                {
                    dict.TryGetValue(g.Key, out var entry);
                    return new DefectParetoItem
                    {
                        DefectCode = g.Key,
                        DefectName = entry.Name.IsNullOrEmpty() ? g.Key : entry.Name,
                        Category = entry.Category,
                        Count = g.Count()
                    };
                })
                .OrderByDescending(e => e.Count)
                .ThenBy(e => e.DefectCode, StringComparer.OrdinalIgnoreCase)
                .ToList();

            // 累计占比：帕累托图的核心，按降序逐项累加（分母 = 已分类总数）
            var cumulative = 0;
            foreach (var item in items)
            {
                cumulative += item.Count;
                item.Share = Rate(item.Count, result.CodedDefects);
                item.CumulativeShare = Rate(cumulative, result.CodedDefects);
            }

            result.ByDefect = items.Take(take).ToList();
            result.DefectKinds = items.Count;
        }

        // 4. 归属类别分布（外观/尺寸/性能/资料），空类别归「未分类」
        result.ByCategory = defects
            .Where(e => !e.DefectCode.IsNullOrEmpty())
            .GroupBy(e =>
            {
                var category = dict.TryGetValue(e.DefectCode, out var entry) ? entry.Category : null;
                return category.IsNullOrEmpty() ? CategoryUnknown : category;
            })
            .Select(g => new DefectCategoryStat { Category = g.Key, Count = g.Count() })
            .OrderByDescending(e => e.Count)
            .ToList();

        // 5. 关键项不合格 Top N：只看已出结论批次里的关键项，且该项整体判为不合格
        var keyItems = new List<InspectOrderItem>();
        foreach (var chunk in Chunk(orderIds, BatchSize))
            keyItems.AddRange(InspectOrderItem.Finder.FindAllByOrderIds(chunk));

        result.KeyItemFails = keyItems
            .Where(e => e.IsKeyItem && e.ItemResult == InspectionJudger.Fail)
            .GroupBy(e => e.InspectItemCode.IsNullOrEmpty() ? e.ItemName : e.InspectItemCode, StringComparer.OrdinalIgnoreCase)
            .Select(g => new KeyItemFailStat
            {
                InspectItemCode = g.First().InspectItemCode,
                // 同一项目在不同单上名称可能被改过，取出现次数最多的那个
                ItemName = g.GroupBy(e => e.ItemName).OrderByDescending(x => x.Count()).Select(x => x.Key).First(),
                FailOrders = g.Select(e => e.OrderId).Distinct().Count(),
                FailItems = g.Count(),
                // 关键项依据：帮主管回溯「凭哪条图纸判的」，取最近一条非空
                Basis = g.Select(e => e.Basis).LastOrDefault(b => !b.IsNullOrEmpty())
            })
            .OrderByDescending(e => e.FailOrders)
            .ThenByDescending(e => e.FailItems)
            .Take(take)
            .ToList();

        return result;
    }

    /// <summary>把列表切成固定大小的块（分批 IN 查询用）。</summary>
    private static IEnumerable<List<T>> Chunk<T>(List<T> source, Int32 size)
    {
        for (var i = 0; i < source.Count; i += size)
            yield return source.GetRange(i, Math.Min(size, source.Count - i));
    }

    /// <summary>缺陷编码 → (名称, 类别)。只按本区间实际出现的编码分批 IN，不整表读取。</summary>
    private static Dictionary<String, (String Name, String Category)> LoadDefectNames(IList<String> codes)
    {
        var dic = new Dictionary<String, (String, String)>(StringComparer.OrdinalIgnoreCase);
        if (codes == null || codes.Count == 0) return dic;

        foreach (var chunk in Chunk(codes.ToList(), BatchSize))
        {
            foreach (var e in Defect.Finder.FindByCodes(chunk))
            {
                if (e.DefectCode.IsNullOrEmpty() || dic.ContainsKey(e.DefectCode)) continue;
                dic[e.DefectCode] = (e.DefectName, e.Category);
            }
        }
        return dic;
    }

    /// <summary>字典里查不到归属类别时的桶名。</summary>
    public const String CategoryUnknown = "Unknown";

    /// <summary>缺陷分析结果。</summary>
    public class DefectAnalysis
    {
        /// <summary>统计起始日期。</summary>
        public DateTime DateFrom { get; set; }

        /// <summary>统计截止日期。</summary>
        public DateTime DateTo { get; set; }

        /// <summary>纳入统计的已出结论批次数。</summary>
        public Int32 JudgedOrders { get; set; }

        /// <summary>不合格件记录总数（含未分类）。</summary>
        public Int32 TotalDefects { get; set; }

        /// <summary>已选缺陷类型的记录数（Pareto 的分母）。</summary>
        public Int32 CodedDefects { get; set; }

        /// <summary>未选缺陷类型的记录数（只写了文字或只传了空值）。</summary>
        public Int32 UncodedDefects { get; set; }

        /// <summary>未分类占比（0~1）：数据质量信号，越高说明检验员越少点类型下拉。</summary>
        public Double UncodedRate { get; set; }

        /// <summary>出现过的缺陷类型个数（截断前）。</summary>
        public Int32 DefectKinds { get; set; }

        /// <summary>缺陷类型 Pareto（降序，含单项占比与累计占比）。</summary>
        public IList<DefectParetoItem> ByDefect { get; set; } = [];

        /// <summary>按归属类别分布（Visual/Dimension/Function/Material/Unknown）。</summary>
        public IList<DefectCategoryStat> ByCategory { get; set; } = [];

        /// <summary>关键项不合格 Top N（按涉及批次数降序）。</summary>
        public IList<KeyItemFailStat> KeyItemFails { get; set; } = [];
    }

    /// <summary>缺陷类型 Pareto 项。</summary>
    public class DefectParetoItem
    {
        /// <summary>缺陷编码。</summary>
        public String DefectCode { get; set; }

        /// <summary>缺陷名称（字典缺失时回落为编码）。</summary>
        public String DefectName { get; set; }

        /// <summary>归属类别。</summary>
        public String Category { get; set; }

        /// <summary>不合格件记录数。</summary>
        public Int32 Count { get; set; }

        /// <summary>占已分类总数的比例（0~1）。</summary>
        public Double Share { get; set; }

        /// <summary>累计占比（0~1，帕累托折线用）。</summary>
        public Double CumulativeShare { get; set; }
    }

    /// <summary>缺陷归属类别分布项。</summary>
    public class DefectCategoryStat
    {
        /// <summary>类别编码（Unknown 表示字典里查不到）。</summary>
        public String Category { get; set; }

        /// <summary>记录数。</summary>
        public Int32 Count { get; set; }
    }

    /// <summary>关键项不合格统计项。</summary>
    public class KeyItemFailStat
    {
        /// <summary>项目编码。</summary>
        public String InspectItemCode { get; set; }

        /// <summary>项目名称。</summary>
        public String ItemName { get; set; }

        /// <summary>涉及批次数（去重）。</summary>
        public Int32 FailOrders { get; set; }

        /// <summary>不合格项次数（同批同项记 1）。</summary>
        public Int32 FailItems { get; set; }

        /// <summary>关键项依据（最近一条非空，便于回溯图纸/条款）。</summary>
        public String Basis { get; set; }
    }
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
