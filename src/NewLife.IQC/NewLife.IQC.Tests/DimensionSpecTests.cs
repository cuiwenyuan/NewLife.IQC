using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>料号尺寸规格（长表）覆盖与按类别缺项校验，见 Doc/14。</summary>
public class DimensionSpecTests
{
    private static InspectPlan SeedDimensionPlan(params String[] codes)
    {
        var plan = new InspectPlan
        {
            PlanCode = "PD-" + Guid.NewGuid().ToString("N").Substring(0, 6),
            Category = InspectPlan.CategoryDimension,
            Version = 1,
            Status = PlanBindingService.StatusPublished,
            Enable = true
        };
        plan.Insert();

        foreach (var code in codes)
        {
            if (InspectItem.FindByInspectItemCode(code) == null)
                new InspectItem { InspectItemCode = code, ItemName = "测量-" + code, Category = InspectPlan.CategoryDimension, Enable = true }.Insert();
            new InspectPlanLine
            {
                PlanId = plan.Id, InspectItemCode = code, Category = InspectPlan.CategoryDimension,
                IsApplicable = true, StdValue = 0, UpperLimit = 0, LowerLimit = 0, Ac = 0
            }.Insert();
        }
        return plan;
    }

    private static ItemMaster SeedItemWithDimensionPlan(String itemCode, InspectPlan plan)
    {
        var item = new ItemMaster { ItemCode = itemCode, ItemName = "尺寸规格测试", DefaultDimensionPlanId = plan.Id, Enable = true };
        item.Insert();
        // 外观硬必选：只验尺寸的用例也要先有外观模板，否则解析层直接拒绝
        TestDb.SeedVisualPlan(item);
        return item;
    }

    private static void SeedSpec(String itemCode, String code, Decimal std, Decimal upper, Decimal lower)
        => new ItemDimensionSpec
        {
            ItemCode = itemCode, InspectItemCode = code, StdValue = std,
            UpperDeviation = upper - std, LowerDeviation = lower - std,
            UpperLimit = upper, LowerLimit = lower, Unit = "mm",
            DecimalPlaces = 2, IncludeUpper = true, IncludeLower = true, Enable = true
        }.Insert();

    [Fact(DisplayName = "尺寸规格：测量项标准值按料号规格覆盖模板，判定字段完整")]
    public void SpecOverridesPlanValues()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-LEN", "D-WID");
            var item = SeedItemWithDimensionPlan("M-DIM", plan);
            SeedSpec("M-DIM", "D-LEN", 100m, 100.2m, 99.8m);
            SeedSpec("M-DIM", "D-WID", 50m, 50.1m, 49.9m);

            var items = new PlanResolveService().FindEffectiveItems("M-DIM");
            // 外观项由夹具的 V-GEN 模板贡献；本用例只断言尺寸两项
            var dimensions = items.Where(e => e.Category == InspectPlan.CategoryDimension).ToList();
            Assert.Equal(2, dimensions.Count);
            var len = dimensions.Single(e => e.InspectItemCode == "D-LEN");
            Assert.Equal(100m, len.StdValue);
            Assert.Equal(100.2m, len.UpperLimit);
            Assert.Equal(99.8m, len.LowerLimit);
            Assert.Equal("mm", len.Unit);
            Assert.Equal(2, len.DecimalPlaces);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "尺寸规格：缺一项规格即报错中断并列出缺项，不静默用 0")]
    public void MissingSpec_AbortsWithDetails()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-LEN", "D-WID");
            SeedItemWithDimensionPlan("M-DIM", plan);
            SeedSpec("M-DIM", "D-LEN", 100m, 100.2m, 99.8m);
            // D-WID 缺规格

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectiveItems("M-DIM"));
            Assert.Contains("D-WID", ex.Message);
            Assert.Contains("缺少 1 项", ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "尺寸规格：不同类别料号用不同测量模板，规格互不影响")]
    public void DifferentCategories_UseDifferentSlotSets()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var planA = SeedDimensionPlan("D-LEN", "D-WID");
            var planB = SeedDimensionPlan("D-OD", "D-ID");
            var itemA = SeedItemWithDimensionPlan("M-A", planA);
            var itemB = SeedItemWithDimensionPlan("M-B", planB);
            SeedSpec("M-A", "D-LEN", 100m, 100.2m, 99.8m);
            SeedSpec("M-A", "D-WID", 50m, 50.1m, 49.9m);
            SeedSpec("M-B", "D-OD", 20m, 20.05m, 19.95m);
            SeedSpec("M-B", "D-ID", 12m, 12.05m, 11.95m);

            var service = new PlanResolveService();
            var a = service.FindEffectiveItems("M-A").Where(e => e.Category == InspectPlan.CategoryDimension);
            var b = service.FindEffectiveItems("M-B").Where(e => e.Category == InspectPlan.CategoryDimension);
            Assert.Equal(new[] { "D-LEN", "D-WID" }, a.Select(e => e.InspectItemCode).OrderBy(e => e).ToArray());
            Assert.Equal(new[] { "D-ID", "D-OD" }, b.Select(e => e.InspectItemCode).OrderBy(e => e).ToArray());
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "尺寸规格：停用的规格行按缺项处理")]
    public void DisabledSpec_TreatedAsMissing()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-LEN");
            SeedItemWithDimensionPlan("M-DIM", plan);
            SeedSpec("M-DIM", "D-LEN", 100m, 100.2m, 99.8m);
            var spec = ItemDimensionSpec.FindByItemCodeAndInspectItemCode("M-DIM", "D-LEN");
            spec.Enable = false;
            spec.Update();

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectiveItems("M-DIM"));
            Assert.Contains("D-LEN", ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
