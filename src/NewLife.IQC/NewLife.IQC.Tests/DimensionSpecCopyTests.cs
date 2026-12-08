using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>料号尺寸规格「从料号复制」（Doc/14）：勾选、三策略、模板连带、批量粘贴。</summary>
public class DimensionSpecCopyTests
{
    private static InspectPlan SeedDimensionPlan(String code)
    {
        var plan = new InspectPlan
        {
            PlanCode = code, Category = InspectPlan.CategoryDimension, Version = 1,
            Status = PlanBindingService.StatusPublished, Enable = true
        };
        plan.Insert();
        new InspectPlanLine
        {
            PlanId = plan.Id, InspectItemCode = "D-LEN", Category = InspectPlan.CategoryDimension,
            IsApplicable = true, Ac = 0, StdValue = 0, UpperLimit = 0, LowerLimit = 0
        }.Insert();
        new InspectPlanLine
        {
            PlanId = plan.Id, InspectItemCode = "D-WID", Category = InspectPlan.CategoryDimension,
            IsApplicable = true, Ac = 0, StdValue = 0, UpperLimit = 0, LowerLimit = 0
        }.Insert();
        return plan;
    }

    private static void SeedItem(String code, Int32 dimensionPlanId = 0)
    {
        var item = new ItemMaster { ItemCode = code, ItemName = "复制-" + code, DefaultDimensionPlanId = dimensionPlanId, Enable = true };
        item.Insert();
        // 外观硬必选：解析链先要外观模板，夹具统一补一个
        TestDb.SeedVisualPlan(item);
    }

    private static void SeedSpec(String code, String project, Decimal std, Decimal upper, Decimal lower, Boolean enable = true)
        => new ItemDimensionSpec
        {
            ItemCode = code, InspectItemCode = project, StdValue = std,
            UpperDeviation = upper - std, LowerDeviation = lower - std,
            UpperLimit = upper, LowerLimit = lower, Unit = "mm", DecimalPlaces = 2,
            IncludeUpper = true, IncludeLower = true, Enable = enable
        }.Insert();

    [Fact(DisplayName = "规格复制：源→多目标批量复制，值口径与源一致")]
    public void Copy_ToMultipleTargets()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItem("SRC"); SeedItem("T1"); SeedItem("T2");
            SeedSpec("SRC", "D-LEN", 100m, 100.1m, 99.9m);
            SeedSpec("SRC", "D-WID", 50m, 50.2m, 49.8m);

            var result = new DimensionSpecCopyService().Copy("SRC", "T1, T2", [],
                DimensionSpecConflictStrategy.Skip, false);

            Assert.True(result.Success, result.Message);
            Assert.Equal(2, result.TargetCount);
            Assert.Equal(4, result.Inserted);
            Assert.Equal(6, ItemDimensionSpec.FindAll().Count); // 源 2 + 两目标各 2
            var t1 = ItemDimensionSpec.FindByItemCodeAndInspectItemCode("T1", "D-LEN");
            Assert.Equal(100m, t1.StdValue);
            Assert.Equal(100.1m, t1.UpperLimit);
            Assert.Equal(0.1m, t1.UpperDeviation);
            Assert.Equal("mm", t1.Unit);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格复制：可勾选项目，默认全部")]
    public void Copy_SelectedItemsOnly()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItem("SRC"); SeedItem("T1");
            SeedSpec("SRC", "D-LEN", 100m, 100.1m, 99.9m);
            SeedSpec("SRC", "D-WID", 50m, 50.2m, 49.8m);

            var result = new DimensionSpecCopyService().Copy("SRC", "T1", ["D-LEN"],
                DimensionSpecConflictStrategy.Skip, false);

            Assert.True(result.Success);
            Assert.Equal(1, result.Inserted);
            Assert.NotNull(ItemDimensionSpec.FindByItemCodeAndInspectItemCode("T1", "D-LEN"));
            Assert.Null(ItemDimensionSpec.FindByItemCodeAndInspectItemCode("T1", "D-WID"));
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格复制：跳过策略保留目标原值，覆盖策略改写")]
    public void Copy_SkipVsOverwrite()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItem("SRC"); SeedItem("T1");
            SeedSpec("SRC", "D-LEN", 100m, 100.1m, 99.9m);
            SeedSpec("T1", "D-LEN", 1m, 1.1m, 0.9m); // 目标已有旧值
            var service = new DimensionSpecCopyService();

            var skipped = service.Copy("SRC", "T1", [], DimensionSpecConflictStrategy.Skip, false);
            Assert.True(skipped.Success);
            Assert.Equal(1, skipped.Skipped);
            Assert.Equal(1m, ItemDimensionSpec.FindByItemCodeAndInspectItemCode("T1", "D-LEN").StdValue);

            var overwritten = service.Copy("SRC", "T1", [], DimensionSpecConflictStrategy.Overwrite, false);
            Assert.True(overwritten.Success);
            Assert.Equal(1, overwritten.Updated);
            Assert.Equal(100m, ItemDimensionSpec.FindByItemCodeAndInspectItemCode("T1", "D-LEN").StdValue);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格复制：报错策略命中冲突整批不落库")]
    public void Copy_ErrorStrategy_AbortsAll()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItem("SRC"); SeedItem("T1"); SeedItem("T2");
            SeedSpec("SRC", "D-LEN", 100m, 100.1m, 99.9m);
            SeedSpec("T1", "D-LEN", 1m, 1.1m, 0.9m); // 唯一冲突

            var result = new DimensionSpecCopyService().Copy("SRC", "T1; T2", [],
                DimensionSpecConflictStrategy.Error, false);

            Assert.False(result.Success);
            Assert.Contains("冲突", result.Errors[0]);
            Assert.Equal(2, ItemDimensionSpec.FindAll().Count); // T2 也没被写入
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格复制：连带把源实际生效的测量模板写到目标例外槽位")]
    public void Copy_WithDimensionPlan()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("PD-COPY");
            SeedItem("SRC", plan.Id); // 源例外槽位直指模板
            SeedItem("T1");
            SeedSpec("SRC", "D-LEN", 100m, 100.1m, 99.9m);
            SeedSpec("SRC", "D-WID", 50m, 50.2m, 49.8m); // 模板两项都要有规格，建单才不中断

            var result = new DimensionSpecCopyService().Copy("SRC", "T1", [],
                DimensionSpecConflictStrategy.Skip, true);

            Assert.True(result.Success);
            Assert.Equal(1, result.PlanBound);
            Assert.Equal(plan.Id, ItemMaster.FindByItemCode("T1").DefaultDimensionPlanId);
            Assert.Single(ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectItemMaster));

            // 建单解析立即生效：目标能取到复制后的规格
            var items = new PlanResolveService().FindEffectiveItems("T1")
                .Where(e => e.Category == InspectPlan.CategoryDimension).ToList();
            Assert.Equal(2, items.Count);
            Assert.Equal(100m, items.Single(e => e.InspectItemCode == "D-LEN").StdValue);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格复制：源走产品分类默认时，连带复制写入实际模板而非 0")]
    public void Copy_InheritedPlan_UsesResolvedId()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("PD-CATEGORY");
            var category = new ItemCategory { Name = "复制分类", DefaultDimensionPlanId = plan.Id, Enable = true };
            category.Insert();
            SeedItem("SRC"); SeedItem("T1");
            var src = ItemMaster.FindByItemCode("SRC");
            src.CategoryId = category.Id;
            src.CategoryName = category.Name;
            src.Update(); // 源槽位 0，走产品分类默认
            SeedSpec("SRC", "D-LEN", 100m, 100.1m, 99.9m);

            var result = new DimensionSpecCopyService().Copy("SRC", "T1", [],
                DimensionSpecConflictStrategy.Skip, true);

            Assert.True(result.Success);
            Assert.Equal(1, result.PlanBound);
            Assert.Equal(plan.Id, ItemMaster.FindByItemCode("T1").DefaultDimensionPlanId);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格复制：停用的源行不被复制；目标料号批量粘贴解析正确")]
    public void Copy_SkipsDisabledSourceRows_AndParsesTargets()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItem("SRC"); SeedItem("T1"); SeedItem("T2"); SeedItem("T3");
            SeedSpec("SRC", "D-LEN", 100m, 100.1m, 99.9m);
            SeedSpec("SRC", "D-WID", 50m, 50.2m, 49.8m, enable: false);

            var parsed = DimensionSpecCopyService.ParseTargets("T1，T2; T3\nT1");
            Assert.Equal(new[] { "T1", "T2", "T3" }, parsed);

            var result = new DimensionSpecCopyService().Copy("SRC", "T1，T2; T3\nT1", [],
                DimensionSpecConflictStrategy.Skip, false);
            Assert.True(result.Success);
            Assert.Equal(3, result.TargetCount);
            Assert.Equal(3, result.Inserted);
            Assert.Null(ItemDimensionSpec.FindByItemCodeAndInspectItemCode("T1", "D-WID"));
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
