using System;
using System.Collections.Generic;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>
/// 抽样服务：负责“抽样件数双模式”解析与检验单录入网格的构造（纯逻辑，可单测）。
/// </summary>
/// <remarks>
/// 实际落库由 <see cref="ReceiptService"/> 编排；本服务只做可复用的纯计算与对象构造，
/// 便于在 xUnit 中直接验证件数钳制、标准快照映射与逐件网格生成，不触碰数据库。
/// </remarks>
public static class SamplingService
{
    #region 常量
    /// <summary>抽样模式：分类件数（外观/尺寸/性能 各自设置）。</summary>
    public const String ModeCategory = "Category";
    /// <summary>抽样模式：统一件数（单一值应用于所有类别）。</summary>
    public const String ModeUnified = "Unified";
    /// <summary>检验项来源：来自物料检验方案（快照）。</summary>
    public const String SourceFromPlan = "FromPlan";
    /// <summary>检验项来源：录入时自由新增（自定义项）。</summary>
    public const String SourceCustom = "Custom";
    #endregion

    #region 抽样件数解析（双模式 + 上限钳制）
    /// <summary>
    /// 三类抽样件数（外观/尺寸/性能）。
    /// </summary>
    public struct SampleCounts
    {
        /// <summary>外观抽检件数。</summary>
        public Int32 Visual;
        /// <summary>尺寸抽检件数。</summary>
        public Int32 Dimension;
        /// <summary>性能抽检件数。</summary>
        public Int32 Function;

        /// <summary>构造三类件数。</summary>
        /// <param name="visual">外观抽检件数。</param>
        /// <param name="dimension">尺寸抽检件数。</param>
        /// <param name="function">性能抽检件数。</param>
        public SampleCounts(Int32 visual, Int32 dimension, Int32 function)
        {
            Visual = visual;
            Dimension = dimension;
            Function = function;
        }
    }

    /// <summary>
    /// 按抽样模式解析三类件数，并统一钳制到 <paramref name="maxLimit"/> 上限（下限 0）。
    /// </summary>
    /// <param name="sampleMode">抽样模式：<see cref="ModeCategory"/> 或 <see cref="ModeUnified"/>。</param>
    /// <param name="unified">统一模式下使用的单一件数。</param>
    /// <param name="visual">分类模式·外观件数。</param>
    /// <param name="dimension">分类模式·尺寸件数。</param>
    /// <param name="function">分类模式·性能件数。</param>
    /// <param name="maxLimit">系统参数抽样上限（当前 10）。</param>
    /// <returns>钳制后的三类件数。</returns>
    public static SampleCounts ResolveSampleCounts(String sampleMode, Int32 unified, Int32 visual, Int32 dimension, Int32 function, Int32 maxLimit)
    {
        if (sampleMode == ModeUnified)
        {
            var c = Clamp(unified, maxLimit);
            return new SampleCounts(c, c, c);
        }
        return new SampleCounts(Clamp(visual, maxLimit), Clamp(dimension, maxLimit), Clamp(function, maxLimit));
    }

    /// <summary>
    /// 将件数钳制到 [0, maxLimit] 区间。
    /// </summary>
    private static Int32 Clamp(Int32 value, Int32 maxLimit) => Math.Max(0, Math.Min(value, maxLimit));
    #endregion

    #region 检验项标准快照构造（未落库）
    /// <summary>
    /// 由物料检验方案明细生成检验单项标准快照（含上下限/单位/判定方式冗余），未落库。
    /// </summary>
    /// <param name="planItem">物料检验方案明细（<see cref="InspectPlanLine"/>）。</param>
    /// <param name="itemName">项目名称（取自检验项目字典；自定义方案项直接传名称）。</param>
    /// <param name="sampleCount">该项实际抽检件数。</param>
    /// <param name="source">来源标记：<see cref="SourceFromPlan"/> 或 <see cref="SourceCustom"/>。</param>
    /// <returns>未保存的 <see cref="InspectOrderItem"/> 实例（OrderId 由调用方回填）。</returns>
    public static InspectOrderItem CreateOrderItemFromPlan(InspectPlanLine planItem, String itemName, Int32 sampleCount, String source)
    {
        return new InspectOrderItem
        {
            InspectItemCode = planItem.InspectItemCode,
            ItemName = itemName,
            Category = planItem.Category,
            Source = source,
            Equipment = planItem.Equipment,
            StdValue = planItem.StdValue,
            UpperLimit = planItem.UpperLimit,
            LowerLimit = planItem.LowerLimit,
            Unit = planItem.Unit,
            DecimalPlaces = planItem.DecimalPlaces,
            IncludeUpper = planItem.IncludeUpper,
            IncludeLower = planItem.IncludeLower,
            Ac = planItem.Ac,
            IsKeyItem = planItem.IsKeyItem,
            ForbidConcession = planItem.ForbidConcession,
            DefaultSampleCount = planItem.DefaultSampleCount,
            ReferenceValue = planItem.ReferenceValue,
            Basis = planItem.Basis,
            SampleCount = sampleCount,
            ItemResult = InspectionJudger.Pending,
            OrderNo = 0
            // OrderId 由调用方在落库前回填
        };
    }
    #endregion

    #region 逐件录入网格构造（未落库）
    /// <summary>
    /// 生成某项“逐件实测值”空网格：第 1..N 件，默认合格（PassFail=Pass），实测值留空。
    /// </summary>
    /// <param name="orderId">检验单 Id。</param>
    /// <param name="itemId">检验项 Id。</param>
    /// <param name="sampleCount">该项抽检件数（即网格列数）。</param>
    /// <param name="valueType">逐件值类型：数值/目视/性能（决定录入形态）。</param>
    /// <returns>未保存的逐件记录列表。</returns>
    public static List<InspectRecord> CreateRecordGrid(Int32 orderId, Int32 itemId, Int32 sampleCount, String valueType)
    {
        // 目视/性能型默认合格（用户仅把异常项点成不合格）；数值型默认 None（未录，按未录默认判定）
        var defaultPass = valueType == InspectionJudger.ValueTypeVisual || valueType == InspectionJudger.ValueTypeFunction
            ? InspectionJudger.Pass
            : InspectionJudger.None;
        var list = new List<InspectRecord>();
        for (var p = 1; p <= sampleCount; p++)
        {
            list.Add(new InspectRecord
            {
                OrderId = orderId,
                ItemId = itemId,
                PieceNo = p,
                ValueType = valueType,
                PassFail = defaultPass, // 目视=合格；数值/性能=None（空白）
                IsNa = false
                // MeasureValue 默认 0 + PassFail=None → 数值型未录即判合格
            });
        }
        return list;
    }
    #endregion

    #region 类别 → 逐件值类型映射
    /// <summary>
    /// 由检验类别推导逐件值类型（视觉=目视，尺寸=数值，性能=性能记录实测值）。
    /// </summary>
    /// <param name="category">检验类别（Visual/Dimension/Function）。</param>
    /// <returns>逐件值类型字符串。</returns>
    public static String ResolveValueType(String category)
    {
        return category switch
        {
            InspectionJudger.CategoryVisual => InspectionJudger.ValueTypeVisual,
            InspectionJudger.CategoryDimension => InspectionJudger.ValueTypeNumeric,
            InspectionJudger.CategoryFunction => InspectionJudger.ValueTypeFunction,
            _ => InspectionJudger.ValueTypeNumeric
        };
    }
    #endregion

    #region 检验单号生成
    /// <summary>单号生成的进程内闸门：避免同一进程并发建单拿到同一流水号。</summary>
    private static readonly Object _orderNoGate = new();

    /// <summary>
    /// 生成检验单号：IQC-yyyyMMdd-###（当日流水号）。
    /// </summary>
    /// <remarks>
    /// 流水号取「当日同前缀的最大序号 + 1」，不再用 Count+1——删草稿或作废会让计数变小，
    /// 从而复用已出现过的单号。进程内用闸门串行化；多进程部署仍需数据库序列/唯一约束兜底。
    /// </remarks>
    /// <returns>形如 <c>IQC-20260808-001</c> 的检验单号。</returns>
    public static String GenerateOrderNo()
    {
        var prefix = $"IQC-{DateTime.Now:yyyyMMdd}-";
        lock (_orderNoGate)
        {
            var last = InspectionOrder.Finder.FindLastOrderNo(prefix);
            var seq = 0;
            if (!String.IsNullOrEmpty(last) && last.Length > prefix.Length
                && Int32.TryParse(last.AsSpan(prefix.Length), out var parsed)) seq = parsed;

            return $"{prefix}{seq + 1:D3}";
        }
    }
    #endregion
}
