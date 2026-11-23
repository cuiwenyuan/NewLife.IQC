using System;
using System.Collections.Generic;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>
/// 检验判定引擎（纯逻辑，无 IO，可独立单测）。
/// </summary>
/// <remarks>
/// 依据需求 FR-04 三级判定模型实现，全部走可配参数，禁止硬编码：
/// <list type="bullet">
///   <item><description>L1 单件单项：数值型按边界规则判定（先四舍五入再比较）；目视/性能型直接采用录入判定；支持逐件级 N/A 与未录默认判定。</description></item>
///   <item><description>L2 单项整体：统计不合格（NG）件数 n，n ≤ 允收数 Ac 则合格，N/A 件不计入分母。</description></item>
///   <item><description>L3 整批：任一项 L2 不合格则整批不合格；关键项 L2 不合格标记一票否决并禁止让步。</description></item>
/// </list>
/// 全程使用 <see cref="Decimal"/>，判定前按 <c>InspectOrderItem.DecimalPlaces</c> 四舍五入，禁用浮点比较。
/// </remarks>
public static class InspectionJudger
{
    #region 判定结果常量（与数据模型枚举对齐）
    /// <summary>合格。</summary>
    public const String Pass = "Pass";
    /// <summary>不合格。</summary>
    public const String Fail = "Fail";
    /// <summary>不适用（N/A）。</summary>
    public const String NA = "NA";
    /// <summary>待定（未录实测值且配置为“待定必录”）。</summary>
    public const String Pending = "Pending";
    /// <summary>无判定（未录入，默认形态）。</summary>
    public const String None = "None";

    /// <summary>检验类别：外观（目视型）。</summary>
    public const String CategoryVisual = "Visual";
    /// <summary>检验类别：尺寸·测量（数值型）。</summary>
    public const String CategoryDimension = "Dimension";
    /// <summary>检验类别：性能测试（记录实测值）。</summary>
    public const String CategoryFunction = "Function";

    /// <summary>逐件值类型：目视。</summary>
    public const String ValueTypeVisual = "目视";
    /// <summary>逐件值类型：数值。</summary>
    public const String ValueTypeNumeric = "数值";
    /// <summary>逐件值类型：性能。</summary>
    public const String ValueTypeFunction = "性能";

    /// <summary>
    /// 未录入实测值时的默认判定策略（设计决策 D-01）。
    /// </summary>
    public enum NoValueJudgment
    {
        /// <summary>未录即判合格（默认，采纳 Excel “所有结果默认合格”）。</summary>
        Pass,
        /// <summary>未录即判不合格。</summary>
        Fail,
        /// <summary>未录标记为待定，提交前强制补录（用于关键项）。</summary>
        Pending
    }
    #endregion

    #region L1 单件单项判定
    /// <summary>
    /// L1 单件单项判定。
    /// </summary>
    /// <param name="record">逐件实测值记录（<see cref="InspectRecord"/>）。</param>
    /// <param name="spec">单项标准快照（<see cref="InspectOrderItem"/>），提供上下限/边界/小数位。</param>
    /// <param name="noValue">未录入实测值时的默认判定策略，默认合格。</param>
    /// <returns>单件判定：<see cref="Pass"/> / <see cref="Fail"/> / <see cref="NA"/> / <see cref="Pending"/>。</returns>
    public static String JudgePiece(InspectRecord record, InspectOrderItem spec, NoValueJudgment noValue = NoValueJudgment.Pass)
    {
        if (record.IsNa) return NA;

        // 目视/性能型：直接采用录入判定（合格/不合格/不适用），不比较数值
        if (record.ValueType == ValueTypeVisual || record.ValueType == ValueTypeFunction)
        {
            if (record.PassFail == Fail) return Fail;
            if (record.PassFail == NA) return NA;
            return Pass;
        }

        // 数值 / 性能型：未录入实测值（PassFail == None）按“未录默认判定”处理。
        // XCode 生成器不产出可空值类型，故“未录”以 PassFail=None 表示（详见 Doc/03 InspectRecord）。
        if (record.PassFail == None)
        {
            switch (noValue)
            {
                case NoValueJudgment.Fail: return Fail;
                case NoValueJudgment.Pending: return Pending;
                default: return Pass;
            }
        }

        // 判定前按小数位四舍五入，避免浮点误差导致误判（质量系统硬要求）
        var rounded = Math.Round(record.MeasureValue, spec.DecimalPlaces, MidpointRounding.AwayFromZero);
        return InTolerance(rounded, spec) ? Pass : Fail;
    }
    #endregion

    #region L2 单项整体判定
    /// <summary>
    /// L2 单项整体判定：统计不合格件数，≤ 允收数 Ac 则合格。
    /// </summary>
    /// <param name="records">该项全部逐件记录（同一 ItemId）。</param>
    /// <param name="spec">单项标准快照。</param>
    /// <param name="noValue">未录默认判定策略，默认合格。</param>
    /// <returns>单项判定：<see cref="Pass"/> / <see cref="Fail"/> / <see cref="NA"/>（全部不适用） / <see cref="Pending"/>（存在待定件）。</returns>
    public static String JudgeItem(IEnumerable<InspectRecord> records, InspectOrderItem spec, NoValueJudgment noValue = NoValueJudgment.Pass)
    {
        var ng = 0;
        var applicable = 0;
        var hasPending = false;

        foreach (var r in records)
        {
            var j = JudgePiece(r, spec, noValue);
            if (j == NA) continue;          // N/A 件不计入分母
            applicable++;
            if (j == Pending) { hasPending = true; continue; }
            if (j == Fail) ng++;
        }

        if (applicable == 0) return NA;    // 全部不适用，无判定分母
        if (hasPending) return Pending;    // 存在待定（必录未录）件，不可终判
        return ng <= spec.Ac ? Pass : Fail;
    }
    #endregion

    #region L3 整批判定
    /// <summary>
    /// 单项 L2 结果（供 L3 整批判定使用，解耦实体依赖，便于纯单测）。
    /// </summary>
    public struct ItemL2Result
    {
        /// <summary>单项 L2 判定结果（Pass/Fail/NA/Pending）。</summary>
        public String ItemResult;
        /// <summary>是否关键项（不合格一票否决）。</summary>
        public Boolean IsKeyItem;
        /// <summary>不合格时是否禁止让步接收。</summary>
        public Boolean ForbidConcession;
    }

    /// <summary>
    /// 整批判定结论。
    /// </summary>
    public class BatchJudgment
    {
        /// <summary>推荐处置：Accept（接受）/ Reject（拒收）。</summary>
        public String Disposition { get; set; }
        /// <summary>是否存在“禁止让步接收”项不合格（此时不可选特采）。</summary>
        public Boolean ForbidConcession { get; set; }
        /// <summary>是否存在关键项不合格（一票否决）。</summary>
        public Boolean HasKeyItemFail { get; set; }
    }

    /// <summary>
    /// L3 整批判定：汇总各单项 L2 结果得出整批合格/不合格，并标记关键项与禁止让步。
    /// </summary>
    /// <param name="items">各单项的 L2 结果集合。</param>
    /// <returns>整批判定结论（<see cref="BatchJudgment"/>）。</returns>
    public static BatchJudgment JudgeBatch(IEnumerable<ItemL2Result> items)
    {
        var anyFail = false;
        var forbid = false;
        var keyFail = false;

        foreach (var it in items)
        {
            if (it.ItemResult != Fail) continue;
            anyFail = true;
            if (it.ForbidConcession) forbid = true;
            if (it.IsKeyItem) keyFail = true;
        }

        return new BatchJudgment
        {
            Disposition = anyFail ? "Reject" : "Accept",
            ForbidConcession = forbid,
            HasKeyItemFail = keyFail
        };
    }
    #endregion

    #region 内部：边界容差比较
    /// <summary>
    /// 判定实测值（已四舍五入）是否落在容差区间内。
    /// </summary>
    /// <remarks>
    /// 约定：上/下限为 <c>0</c> 表示“该侧未配置边界”（跳过该侧判定）。
    /// 边界含/不含由 <c>IncludeUpper</c> / <c>IncludeLower</c> 控制，支持单边与混合区间。
    /// </remarks>
    private static Boolean InTolerance(Decimal value, InspectOrderItem spec)
    {
        var upperOk = spec.UpperLimit == 0m
            ? true
            : (spec.IncludeUpper ? value <= spec.UpperLimit : value < spec.UpperLimit);

        var lowerOk = spec.LowerLimit == 0m
            ? true
            : (spec.IncludeLower ? value >= spec.LowerLimit : value > spec.LowerLimit);

        return upperOk && lowerOk;
    }
    #endregion
}
