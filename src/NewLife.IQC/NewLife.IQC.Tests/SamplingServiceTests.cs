using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// SamplingService 抽样服务单测（纯构造，无 IO）。
/// 覆盖 FR-03-02a 双模式件数解析 + 上限钳制，以及标准快照/逐件网格构造。
/// </summary>
public class SamplingServiceTests
{
    #region 抽样件数双模式
    [Fact(DisplayName = "双模式·分类件数：各自解析并钳制到上限")]
    public void SampleCounts_CategoryMode_Clamped()
    {
        var c = SamplingService.ResolveSampleCounts(SamplingService.ModeCategory, 0, 5, 3, 1, 10);
        Assert.Equal(5, c.Visual);
        Assert.Equal(3, c.Dimension);
        Assert.Equal(1, c.Function);

        // 超过上限 10 → 钳制
        var over = SamplingService.ResolveSampleCounts(SamplingService.ModeCategory, 0, 99, 20, 15, 10);
        Assert.Equal(10, over.Visual);
        Assert.Equal(10, over.Dimension);
        Assert.Equal(10, over.Function);
    }

    [Fact(DisplayName = "双模式·统一件数：单一值应用于三类并钳制")]
    public void SampleCounts_UnifiedMode_Clamped()
    {
        var c = SamplingService.ResolveSampleCounts(SamplingService.ModeUnified, 7, 5, 3, 1, 10);
        Assert.Equal(7, c.Visual);
        Assert.Equal(7, c.Dimension);
        Assert.Equal(7, c.Function);

        var over = SamplingService.ResolveSampleCounts(SamplingService.ModeUnified, 50, 5, 3, 1, 10);
        Assert.Equal(10, over.Visual);
        Assert.Equal(10, over.Dimension);
        Assert.Equal(10, over.Function);

        // 下限不为负
        var neg = SamplingService.ResolveSampleCounts(SamplingService.ModeUnified, -5, 5, 3, 1, 10);
        Assert.Equal(0, neg.Visual);
    }
    #endregion

    #region 检验项标准快照构造
    [Fact(DisplayName = "标准快照：由方案明细映射且未落库（OrderId=0）")]
    public void OrderItemSnapshot_FromPlan()
    {
        var plan = new InspectPlanLine
        {
            InspectItemCode = "D001",
            Category = InspectionJudger.CategoryDimension,
            Equipment = "卡尺",
            StdValue = 50m,
            UpperLimit = 50.10m,
            LowerLimit = 49.90m,
            Unit = "mm",
            DecimalPlaces = 2,
            IncludeUpper = true,
            IncludeLower = true,
            Ac = 0,
            IsKeyItem = true,
            ForbidConcession = true,
            DefaultSampleCount = 3,
            ReferenceValue = "无"
        };

        var oi = SamplingService.CreateOrderItemFromPlan(plan, "长度", 3, SamplingService.SourceFromPlan);
        Assert.Equal(0, oi.OrderId); // 未落库
        Assert.Equal("D001", oi.InspectItemCode);
        Assert.Equal("长度", oi.ItemName);
        Assert.Equal("Dimension", oi.Category);
        Assert.Equal(SamplingService.SourceFromPlan, oi.Source);
        Assert.Equal("卡尺", oi.Equipment);
        Assert.Equal(50.10m, oi.UpperLimit);
        Assert.Equal(49.90m, oi.LowerLimit);
        Assert.Equal(2, oi.DecimalPlaces);
        Assert.True(oi.IsKeyItem);
        Assert.True(oi.ForbidConcession);
        Assert.Equal(3, oi.SampleCount);
        Assert.Equal(InspectionJudger.Pending, oi.ItemResult);
    }
    #endregion

    #region 逐件录入网格构造
    [Fact(DisplayName = "逐件网格：列数=件数；目视默认合格、数值默认 None(未录)")]
    public void RecordGrid_VisualVsNumericDefaults()
    {
        var visual = SamplingService.CreateRecordGrid(1, 10, 5, InspectionJudger.ValueTypeVisual);
        Assert.Equal(5, visual.Count);
        Assert.All(visual, r => Assert.Equal(InspectionJudger.Pass, r.PassFail));
        Assert.All(visual, r => Assert.Equal(InspectionJudger.ValueTypeVisual, r.ValueType));

        var numeric = SamplingService.CreateRecordGrid(1, 11, 3, InspectionJudger.ValueTypeNumeric);
        Assert.Equal(3, numeric.Count);
        Assert.All(numeric, r => Assert.Equal(InspectionJudger.None, r.PassFail)); // 空白未录
        Assert.Equal(new[] { 1, 2, 3 }, numeric.Select(r => r.PieceNo).ToArray()); // PieceNo 从 1 递增
        Assert.Equal(3, numeric[2].PieceNo);
    }

    [Fact(DisplayName = "类别→逐件值类型映射：外观=目视、尺寸=数值、性能=性能")]
    public void ValueTypeMapping_ByCategory()
    {
        Assert.Equal(InspectionJudger.ValueTypeVisual, SamplingService.ResolveValueType(InspectionJudger.CategoryVisual));
        Assert.Equal(InspectionJudger.ValueTypeNumeric, SamplingService.ResolveValueType(InspectionJudger.CategoryDimension));
        Assert.Equal(InspectionJudger.ValueTypeFunction, SamplingService.ResolveValueType(InspectionJudger.CategoryFunction));
    }
    #endregion

    #region 单号生成
    [Fact(DisplayName = "单号生成：删草稿后按最大序号续编，不复用已出现过的单号")]
    public void GenerateOrderNo_AfterDelete_DoesNotReuse()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var first = SamplingService.GenerateOrderNo();
            var row1 = new InspectionOrder
            {
                OrderNo = first, RCNumber = "RC-SEQ-1", Status = "Draft", Disposition = "Pending"
            };
            row1.Insert();

            var second = SamplingService.GenerateOrderNo();
            Assert.NotEqual(first, second);
            var row2 = new InspectionOrder
            {
                OrderNo = second, RCNumber = "RC-SEQ-2", Status = "Review", Disposition = "Accept"
            };
            row2.Insert();

            // 删掉中间一张草稿：Count+1 会退回到 002 撞已存在的单号，Max+1 应继续给 003
            row1.Delete();
            var third = SamplingService.GenerateOrderNo();
            Assert.Equal($"{first.Substring(0, first.LastIndexOf('-') + 1)}003", third);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion
}
