using System;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 运维页下沉后的服务层行为（《22》D2）：尺寸规格查询服务与料号维护板服务。
/// </summary>
/// <remarks>
/// 这两个服务是从控制器里整段搬出来的，所以本组用例盯的是<b>搬完口径不变</b>：
/// 两级模板解析（料号例外 → 分类默认）、源料号搜索的总数语义、规格行排序、启停后的缓存清理返回值。
/// </remarks>
public class OpsBoardServiceTests
{
    #region 夹具
    private static InspectPlan SeedPlan(String planCode, Int32 version, String category, String status = PlanBindingService.StatusPublished)
    {
        var plan = new InspectPlan { PlanCode = planCode, Version = version, Category = category, Status = status, Enable = true };
        plan.Insert();
        return plan;
    }

    private static ItemCategory SeedCategory(String name, Int32 dimensionPlanId = 0)
    {
        var category = new ItemCategory { Name = name, Enable = true, DefaultDimensionPlanId = dimensionPlanId };
        category.Insert();
        return category;
    }

    private static ItemMaster SeedItem(String itemCode, Int32 categoryId = 0, Int32 dimensionPlanId = 0, String categoryName = null)
    {
        var item = new ItemMaster
        {
            ItemCode = itemCode,
            ItemName = $"物料{itemCode}",
            CategoryId = categoryId,
            CategoryName = categoryName,
            DefaultDimensionPlanId = dimensionPlanId,
            Enable = true
        };
        item.Insert();
        return item;
    }

    private static void SeedSpec(String itemCode, String inspectItemCode, Decimal stdValue = 10)
    {
        new ItemDimensionSpec
        {
            ItemCode = itemCode,
            InspectItemCode = inspectItemCode,
            StdValue = stdValue,
            UpperLimit = stdValue + 1,
            LowerLimit = stdValue - 1,
            Unit = "mm",
            Enable = true
        }.Insert();
    }
    #endregion

    [Fact(DisplayName = "尺寸源料号搜索：关键字过滤后总数是全量，条数受 take 钳制")]
    public void SearchSources_FiltersAndCapsTake()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItem("A-100");
            SeedItem("A-200");
            SeedItem("B-300");
            SeedSpec("A-100", "D001");
            SeedSpec("A-100", "D002");
            SeedSpec("A-200", "D001");
            SeedSpec("B-300", "D001");

            var service = new DimensionSpecQueryService();

            var all = service.SearchSources(null, 0);
            Assert.Equal(3, all.Total);
            Assert.Equal(3, all.Items.Count);
            Assert.Equal("A-100", all.Items[0].ItemCode);
            Assert.Equal(2, all.Items[0].SpecCount);
            Assert.Equal("物料A-100", all.Items[0].ItemName);

            // 关键字命中 2 条，take=1 只回 1 条但当页之外的总数照旧
            var page = service.SearchSources("A-2", 1);
            Assert.Equal(1, page.Total);
            Assert.Single(page.Items);
            Assert.Equal("A-200", page.Items[0].ItemCode);

            var capped = service.SearchSources("A-", 1);
            Assert.Equal(2, capped.Total);
            Assert.Single(capped.Items);

            // take 超过上限按 200 处理，不报错
            var huge = service.SearchSources(null, 9999);
            Assert.Equal(3, huge.Items.Count);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "尺寸源料号搜索：模板标题按「料号例外 → 分类默认」两级解析")]
    public void SearchSources_ResolvesPlanTitle()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var byCategory = SeedPlan("PD-0001", 1, InspectPlan.CategoryDimension);
            var byItem = SeedPlan("PD-0002", 3, InspectPlan.CategoryDimension);
            var category = SeedCategory("电机类", byCategory.Id);
            SeedItem("M-001", category.Id, 0, "电机类");
            SeedItem("M-002", category.Id, byItem.Id, "电机类");
            SeedSpec("M-001", "D001");
            SeedSpec("M-002", "D001");

            var items = new DimensionSpecQueryService().SearchSources(null, 50).Items;
            var m1 = items.Single(e => e.ItemCode == "M-001");
            var m2 = items.Single(e => e.ItemCode == "M-002");

            Assert.Equal("PD-0001 v1", m1.DimensionPlanTitle);
            Assert.Equal("PD-0002 v3", m2.DimensionPlanTitle);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "尺寸规格行：按检验项目编码升序并带字典名称")]
    public void GetRows_OrdersByInspectItemCode()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new InspectItem { InspectItemCode = "D002", ItemName = "内径", Category = "Dimension", Enable = true }.Insert();
            SeedSpec("M-001", "D002", 20);
            SeedSpec("M-001", "D001", 10);

            var rows = new DimensionSpecQueryService().GetRows("M-001");
            Assert.Equal(2, rows.Count);
            Assert.Equal("D001", rows[0].InspectItemCode);
            Assert.Equal("D002", rows[1].InspectItemCode);
            Assert.Equal("内径", rows[1].ItemName);
            Assert.Empty(new DimensionSpecQueryService().GetRows(" "));
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类选项：带默认尺寸模板标题，停用分类不出现")]
    public void GetCategoryOptions_IncludesPlanTitle()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = SeedPlan("PD-0009", 2, InspectPlan.CategoryDimension);
            SeedCategory("电机类", plan.Id);
            var offCategory = SeedCategory("结构件");
            offCategory.Enable = false;
            offCategory.Update();

            var options = new DimensionSpecQueryService().GetCategoryOptions();
            var motor = options.Single(e => e.Name == "电机类");
            Assert.Equal("PD-0009 v2", motor.DimensionPlanTitle);
            Assert.DoesNotContain(options, e => e.Name == "结构件");
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "维护统计：规格数少于模板适用项数即计入规格不全")]
    public void BuildStats_CountsIncompleteItems()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new InspectItem { InspectItemCode = "D001", ItemName = "外径", Category = "Dimension", Enable = true }.Insert();
            new InspectItem { InspectItemCode = "D002", ItemName = "内径", Category = "Dimension", Enable = true }.Insert();
            var plan = SeedPlan("PD-0100", 1, InspectPlan.CategoryDimension);
            new InspectPlanLine { PlanId = plan.Id, InspectItemCode = "D001", Category = "Dimension", IsApplicable = true, Ac = 0 }.Insert();
            new InspectPlanLine { PlanId = plan.Id, InspectItemCode = "D002", Category = "Dimension", IsApplicable = true, Ac = 0 }.Insert();

            var category = SeedCategory("电机类", plan.Id);
            SeedItem("M-001", category.Id, 0, "电机类");
            SeedItem("M-002", category.Id, 0, "电机类");
            SeedSpec("M-001", "D001");
            SeedSpec("M-001", "D002");

            var stats = new DimensionSpecQueryService().BuildStats();
            Assert.Equal(2, stats.EnabledItems);
            Assert.Equal(2, stats.WithCategory);
            Assert.Equal(1, stats.IncompleteItems);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "料号维护板：回带两级解析标题与缺口计数，Plan 池只含已发布启用")]
    public void Load_ResolvesSlotTitles()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var published = SeedPlan("PV-0001", 1, InspectPlan.CategoryVisual);
            var frozen = SeedPlan("PV-0002", 2, InspectPlan.CategoryVisual, InspectPlan.StatusFreezed);
            var disabled = SeedPlan("PV-0003", 1, InspectPlan.CategoryVisual);
            disabled.Enable = false;
            disabled.Update();

            var category = SeedCategory("电机类");
            category.DefaultVisualPlanId = frozen.Id;
            category.Update();
            SeedItem("M-001", category.Id, 0, "电机类");
            SeedItem("M-002", category.Id, 0, "电机类");
            var own = ItemMaster.FindByItemCode("M-002");
            own.DefaultVisualPlanId = published.Id;
            own.Update();

            var board = new ItemMasterBoardService().Load(1, 50, null, false, false, true);

            Assert.Equal(2, board.TotalCount);
            Assert.Equal(1, board.PageIndex);
            Assert.Equal(50, board.PageSize);
            Assert.True(board.CanBindPlans);
            Assert.Single(board.Plans);
            Assert.Equal("PV-0001", board.Plans[0].PlanCode);
            Assert.Single(board.Categories);

            var m1 = board.Items.Single(e => e.ItemCode == "M-001");
            var m2 = board.Items.Single(e => e.ItemCode == "M-002");
            // M-001 无料号例外 → 回落分类默认（已冻结的 PV-0002 v2 仍显示标题，而不是 #id）
            Assert.Equal("PV-0002 v2", m1.VisualPlanTitle);
            Assert.Equal("PV-0001 v1", m2.VisualPlanTitle);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "料号启停：存在返回 true 并落库，不存在返回 false")]
    public void SetEnabled_TogglesAndReportsMissing()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItem("M-001");

            var service = new ItemMasterBoardService();
            Assert.True(service.SetEnabled(ItemMaster.FindByItemCode("M-001").Id, false));
            Assert.False(ItemMaster.FindByItemCode("M-001").Enable);

            Assert.False(service.SetEnabled(999999, true));
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
