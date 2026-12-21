using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>料号页「尺寸规格」抽屉（Doc/14 §7）：维护清单口径与审计原因。</summary>
public class DimensionSpecMaintenanceTests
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
                new InspectItem
                {
                    InspectItemCode = code, ItemName = "测量-" + code,
                    Category = InspectPlan.CategoryDimension, Equipment = "游标卡尺", Enable = true
                }.Insert();
            new InspectPlanLine
            {
                PlanId = plan.Id, InspectItemCode = code, Category = InspectPlan.CategoryDimension,
                IsApplicable = true, StdValue = 0, UpperLimit = 0, LowerLimit = 0, Ac = 0
            }.Insert();
        }

        return plan;
    }

    private static ItemMaster SeedItem(String itemCode, Int32 dimensionPlanId, Boolean withVisual = true)
    {
        var item = new ItemMaster
        {
            ItemCode = itemCode, ItemName = "维护清单测试", DefaultDimensionPlanId = dimensionPlanId, Enable = true
        };
        item.Insert();
        if (withVisual) TestDb.SeedVisualPlan(item);
        return item;
    }

    private static void SeedSpec(String itemCode, String code, Decimal std, Decimal upper, Decimal lower, Boolean enable = true)
        => new ItemDimensionSpec
        {
            ItemCode = itemCode, InspectItemCode = code, StdValue = std,
            UpperDeviation = upper - std, LowerDeviation = lower - std,
            UpperLimit = upper, LowerLimit = lower, Unit = "mm",
            DecimalPlaces = 2, IncludeUpper = true, IncludeLower = true, Enable = enable
        }.Insert();

    [Fact(DisplayName = "维护清单：模板适用项全量返回，已配行带值、未配行只带检具提示")]
    public void BuildMaintenance_ListsTemplateItemsWithValues()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-LEN", "D-WID");
            SeedItem("M-MNT", plan.Id);
            SeedSpec("M-MNT", "D-LEN", 100m, 100.2m, 99.8m);
            // D-WID 未配规格

            var result = new DimensionSpecQueryService().BuildMaintenance("M-MNT");

            Assert.Equal("M-MNT", result.ItemCode);
            Assert.False(result.NoTemplate);
            Assert.Equal($"{plan.PlanCode} v1", result.DimensionPlanTitle);
            Assert.Equal(new[] { "D-LEN", "D-WID" }, result.Rows.Select(e => e.InspectItemCode).OrderBy(e => e).ToArray());

            var len = result.Rows.Single(e => e.InspectItemCode == "D-LEN");
            Assert.True(len.InTemplate);
            Assert.True(len.Configured);
            Assert.True(len.Enable);
            Assert.Equal(100m, len.StdValue);
            Assert.Equal(0.2m, len.UpperDeviation);
            Assert.Equal(-0.2m, len.LowerDeviation);
            Assert.Equal(100.2m, len.UpperLimit);
            Assert.Equal("mm", len.Unit);
            Assert.Equal(2, len.DecimalPlaces);

            var wid = result.Rows.Single(e => e.InspectItemCode == "D-WID");
            Assert.True(wid.InTemplate);
            Assert.False(wid.Configured);
            Assert.Null(wid.StdValue);
            Assert.Equal("游标卡尺", wid.Equipment);   // 未配行给字典默认，供抽屉预填
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "维护清单：模板外历史规格行也返回并标注，避免旧数据彻底没有入口")]
    public void BuildMaintenance_KeepsOutOfTemplateRows()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-LEN");
            SeedItem("M-ORPHAN", plan.Id);
            SeedSpec("M-ORPHAN", "D-LEN", 10m, 10.1m, 9.9m);
            SeedSpec("M-ORPHAN", "D-OLD", 5m, 5.1m, 4.9m);   // 模板里已没有这一项

            var result = new DimensionSpecQueryService().BuildMaintenance("M-ORPHAN");

            Assert.Equal(2, result.Rows.Count);
            Assert.Equal("D-LEN", result.Rows[0].InspectItemCode);
            Assert.True(result.Rows[0].InTemplate);

            var orphan = result.Rows.Single(e => e.InspectItemCode == "D-OLD");
            Assert.False(orphan.InTemplate);
            Assert.True(orphan.Configured);
            Assert.Equal(5m, orphan.StdValue);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "维护清单：未配尺寸模板不报外观模板缺失，只返回 NoTemplate 与残留行")]
    public void BuildMaintenance_NoDimensionTemplate_DoesNotRequireVisualPlan()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 无外观模板、无尺寸模板的料号：建单会拒绝，但维护尺寸规格不应被外观前置条件卡住
            SeedItem("M-NOPLAN", 0, withVisual: false);
            SeedSpec("M-NOPLAN", "D-OLD", 1m, 1.1m, 0.9m);

            var result = new DimensionSpecQueryService().BuildMaintenance("M-NOPLAN");

            Assert.True(result.NoTemplate);
            Assert.Null(result.DimensionPlanTitle);
            Assert.Equal("D-OLD", Assert.Single(result.Rows).InspectItemCode);
            Assert.False(result.Rows[0].InTemplate);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "维护清单与缺规格预检同源：维护清单里的未配行 = 预检报缺的行")]
    public void BuildMaintenance_SameSourceAsMissingSpecs()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-LEN", "D-WID", "D-THK");
            SeedItem("M-SAME", plan.Id);
            SeedSpec("M-SAME", "D-LEN", 100m, 100.2m, 99.8m);
            SeedSpec("M-SAME", "D-WID", 50m, 50.1m, 49.9m);

            var service = new PlanResolveService();
            var template = service.FindDimensionTemplateItems("M-SAME");
            var missing = service.FindMissingSpecs("M-SAME");

            Assert.Equal(
                template.Items.Select(e => e.InspectItemCode).OrderBy(e => e).ToArray(),
                new[] { "D-LEN", "D-THK", "D-WID" });
            Assert.Equal("D-THK", Assert.Single(missing.Missing).InspectItemCode);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "就地补录：审计原因缺省记检验录入页，维护抽屉自带原因可区分入口")]
    public void Quick_Reason_RecordedInChangeLog()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-REASON");
            SeedItem("M-RSN", plan.Id);

            var service = new DimensionSpecQuickService();
            var first = service.QuickAdd(new DimensionSpecQuickRequest
            {
                ItemCode = "M-RSN",
                Reason = "料号页尺寸规格维护",
                Rows = [new DimensionSpecQuickRow { InspectItemCode = "D-REASON", StdValue = 12m, UpperDeviation = 0.1m, LowerDeviation = -0.1m }]
            });
            Assert.True(first.Success);

            var log = ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectItemDimensionSpec)
                .OrderByDescending(e => e.Id).First();
            Assert.Equal("M-RSN|D-REASON", log.ObjectId);
            Assert.Contains("料号页尺寸规格维护新增", log.NewValue);

            // 覆盖已有值并带原因：字段级日志之外的整行事件记下来源入口
            var second = service.QuickAdd(new DimensionSpecQuickRequest
            {
                ItemCode = "M-RSN",
                Reason = "料号页尺寸规格维护",
                Rows = [new DimensionSpecQuickRow { InspectItemCode = "D-REASON", StdValue = 13m, UpperDeviation = 0.1m, LowerDeviation = -0.1m }]
            });
            Assert.True(second.Success);
            Assert.Equal(1, second.Updated);

            var logs = ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectItemDimensionSpec).ToList();
            Assert.Contains(logs, e => e.FieldName == "*" && e.NewValue == "料号页尺寸规格维护");
            Assert.Contains(logs, e => e.FieldName == nameof(ItemDimensionSpec.StdValue) && e.NewValue.Contains("13"));
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "就地补录：不传原因时仍按检验录入页口径留痕（旧调用不受影响）")]
    public void Quick_WithoutReason_KeepsLegacyText()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-LEGACY");
            SeedItem("M-LEGACY", plan.Id);

            var result = new DimensionSpecQuickService().QuickAdd(new DimensionSpecQuickRequest
            {
                ItemCode = "M-LEGACY",
                Rows = [new DimensionSpecQuickRow { InspectItemCode = "D-LEGACY", StdValue = 8m, UpperDeviation = 0.05m, LowerDeviation = -0.05m }]
            });
            Assert.True(result.Success);

            var log = ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectItemDimensionSpec)
                .OrderByDescending(e => e.Id).First();
            Assert.Contains("检验录入页就地补录新增", log.NewValue);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "缺规格预检：外观模板未配不阻断尺寸缺规格提示（不再走 FindEffectivePlans）")]
    public void FindMissingSpecs_NoVisualPlan_StillReportsDimensionGaps()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 有尺寸模板、无外观模板、尺寸规格未配：预检应照常报缺，而不是抛「外观必检」
            var plan = SeedDimensionPlan("D-NOVIS");
            SeedItem("M-NOVIS", plan.Id, withVisual: false);

            var missing = new PlanResolveService().FindMissingSpecs("M-NOVIS");

            Assert.Equal("M-NOVIS", missing.ItemCode);
            Assert.Equal("D-NOVIS", Assert.Single(missing.Missing).InspectItemCode);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "建单解析：两料号共用同一尺寸模板，各自规格值不串（模板明细实体不被污染）")]
    public void FindEffectiveItems_SharedTemplate_DoesNotLeakSpecAcrossItems()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedDimensionPlan("D-SHARE");
            SeedItem("M-A", plan.Id);
            SeedItem("M-B", plan.Id);
            SeedSpec("M-A", "D-SHARE", 100m, 100.5m, 99.5m);
            SeedSpec("M-B", "D-SHARE", 200m, 201m, 199m);

            var service = new PlanResolveService();
            var a = service.FindEffectiveItems("M-A").Single(e => e.InspectItemCode == "D-SHARE");
            var b = service.FindEffectiveItems("M-B").Single(e => e.InspectItemCode == "D-SHARE");

            // 各自拿到自己的标准值；若解析时改了缓存里的模板行，第二次会把 A 的 100 串给 B
            Assert.Equal(100m, a.StdValue);
            Assert.Equal(200m, b.StdValue);
            // 模板明细本身保留模板原值，未被任一次解析改写
            Assert.Equal(0m, InspectPlanLine.FindAllApplicable(plan.Id).Single().StdValue);
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
