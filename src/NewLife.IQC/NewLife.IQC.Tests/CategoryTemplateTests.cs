using System;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>分类模板（外观/尺寸/功能）按产品分类复用与汇总规则，见 Doc/13 v2.0。</summary>
public class CategoryTemplateTests
{
    #region 夹具
    private static InspectPlan SeedPlan(String code, String category, String itemCode, String itemName = null, Int32 version = 1, String status = "Published")
    {
        var plan = new InspectPlan
        {
            PlanCode = code,
            Category = category,
            Version = version,
            Status = status,
            Enable = true
        };
        plan.Insert();

        if (!String.IsNullOrEmpty(itemCode))
        {
            if (InspectItem.FindByInspectItemCode(itemCode) == null)
                new InspectItem { InspectItemCode = itemCode, ItemName = itemName ?? itemCode, Category = category, Enable = true }.Insert();

            new InspectPlanLine
            {
                PlanId = plan.Id,
                InspectItemCode = itemCode,
                Category = category,
                IsApplicable = true,
                Ac = 0
            }.Insert();
        }

        return plan;
    }

    private static (ItemCategory category, ItemMaster item) SeedCategory(String itemCode = "M-CAT")
    {
        var category = new ItemCategory { Name = "精密结构件", Enable = true };
        category.Insert();
        var item = new ItemMaster
        {
            ItemCode = itemCode,
            ItemName = "分类模板测试物料",
            CategoryId = category.Id,
            CategoryName = category.Name,
            Enable = true
        };
        item.Insert();
        TestDb.SeedDimensionSpec(itemCode, "D001", 50m, 50.10m, 49.90m);
        return (category, item);
    }
    #endregion

    [Fact(DisplayName = "分类模板：三槽位取产品分类默认，汇总顺序为外观→尺寸→功能")]
    public void CategoryDefaults_ResolveAndMergeInOrder()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var visual = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var dimension = SeedPlan("PD", InspectPlan.CategoryDimension, "D001");
            var function = SeedPlan("PF", InspectPlan.CategoryFunction, "F001");
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = visual.Id;
            category.DefaultDimensionPlanId = dimension.Id;
            category.DefaultFunctionPlanId = function.Id;
            category.Update();

            var service = new PlanResolveService();
            var plans = service.FindEffectivePlans(item.ItemCode);
            Assert.Equal(visual.Id, plans.Visual.Id);
            Assert.Equal(dimension.Id, plans.Dimension.Id);
            Assert.Equal(function.Id, plans.Function.Id);

            var items = service.FindEffectiveItems(item.ItemCode);
            Assert.Equal(new[] { "V001", "D001", "F001" }, items.Select(e => e.InspectItemCode).ToArray());
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：料号例外只覆盖外观，尺寸/功能仍取分类默认")]
    public void ItemOverride_OnlyAffectsItsCategory()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var visualDefault = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var visualOverride = SeedPlan("PV2", InspectPlan.CategoryVisual, "V002", version: 2);
            var dimension = SeedPlan("PD", InspectPlan.CategoryDimension, "D001");
            var function = SeedPlan("PF", InspectPlan.CategoryFunction, "F001");
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = visualDefault.Id;
            category.DefaultDimensionPlanId = dimension.Id;
            category.DefaultFunctionPlanId = function.Id;
            category.Update();
            item.DefaultVisualPlanId = visualOverride.Id;
            item.Update();

            var plans = new PlanResolveService().FindEffectivePlans(item.ItemCode);
            Assert.Equal(visualOverride.Id, plans.Visual.Id);
            Assert.Equal(dimension.Id, plans.Dimension.Id);
            Assert.Equal(function.Id, plans.Function.Id);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：槽位为 0 表示该类不检，不生成该类检验项")]
    public void EmptySlot_MeansNoInspection()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var visual = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var function = SeedPlan("PF", InspectPlan.CategoryFunction, "F001");
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = visual.Id;
            category.DefaultFunctionPlanId = function.Id;
            category.Update();
            // 分类未设尺寸模板 → 尺寸不检

            var service = new PlanResolveService();
            Assert.Null(service.FindEffectivePlans(item.ItemCode).Dimension);
            var items = service.FindEffectiveItems(item.ItemCode);
            Assert.Equal(2, items.Count);
            Assert.DoesNotContain(items, e => e.Category == InspectPlan.CategoryDimension);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：模板类别与槽位错配时拒绝建单并指出分类名")]
    public void WrongCategory_IsRejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var wrong = SeedPlan("PX", InspectPlan.CategoryDimension, "D001");
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = wrong.Id;
            category.Update();

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectivePlans(item.ItemCode));
            Assert.Contains("应为 Visual", ex.Message);
            Assert.Contains(category.Name, ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：同类别同项目码重复时中断汇总，不静默覆盖")]
    public void DuplicateItemCode_IsRejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var categoryVisual = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var overrideVisual = SeedPlan("PV2", InspectPlan.CategoryVisual, "V001", version: 2);
            new InspectPlanLine
            {
                PlanId = overrideVisual.Id,
                InspectItemCode = "V001",
                Category = InspectPlan.CategoryVisual,
                IsApplicable = true
            }.Insert();
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = categoryVisual.Id;
            category.Update();
            item.DefaultVisualPlanId = overrideVisual.Id;
            item.Update();

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectiveItems(item.ItemCode));
            Assert.Contains("模板汇总冲突", ex.Message);
            Assert.Contains("V001", ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：换版同时更新料号例外指针与产品分类默认指针")]
    public void Rebind_UpdatesBothItemAndCategoryPointers()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var v1 = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var v2 = SeedPlan("PV", InspectPlan.CategoryVisual, "V002", version: 2);
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = v1.Id;
            category.Update();
            item.DefaultVisualPlanId = v1.Id;
            item.Update();

            var changed = new PlanBindingService().Rebind(v1.Id, v2.Id);

            Assert.Equal(2, changed);
            Assert.Equal(v2.Id, ItemCategory.FindById(category.Id).DefaultVisualPlanId);
            Assert.Equal(v2.Id, ItemMaster.FindByItemCode(item.ItemCode).DefaultVisualPlanId);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：分类默认绑定拒绝跨类别（外观槽位不能绑尺寸模板）")]
    public void CategoryDefault_RejectsWrongCategory()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dimension = SeedPlan("PD", InspectPlan.CategoryDimension, "D001");
            var (category, _) = SeedCategory();

            var ex = Assert.Throws<IqcBusinessException>(() => new ItemCategoryService().BindPlans(
                new Services.Dtos.ItemCategoryPlanDto
                {
                    Id = category.Id,
                    VisualPlanId = dimension.Id,
                    DimensionPlanId = 0,
                    FunctionPlanId = 0
                }));
            Assert.Contains("应为 Visual", ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：未分类料号解析失败并提示未分类")]
    public void Uncategorized_Item_IsRejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new ItemMaster { ItemCode = "M-NONE", ItemName = "未分类", Enable = true }.Insert();

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectivePlans("M-NONE"));
            Assert.Contains("未分类", ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：指针指向已冻结历史版本仍能建单——发布新版不打断存量料号")]
    public void FreezedPointer_StillResolvesAndBuilds()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // v1 已发布 → 之后被 v2 发布时自动冻结，料号指针仍停在 v1
            var v1 = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var v2 = SeedPlan("PV", InspectPlan.CategoryVisual, "V002", version: 2);
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = v1.Id;
            category.Update();
            item.DefaultVisualPlanId = v1.Id;
            item.Update();

            var frozen = new PlanBindingService().Publish(v2.Id);
            Assert.Equal(1, frozen);
            Assert.Equal(InspectPlan.StatusFreezed, InspectPlan.FindById(v1.Id).Status);

            // 解析：分类默认与料号例外都指向冻结版本，仍然可用
            var plans = new PlanResolveService().FindEffectivePlans(item.ItemCode);
            Assert.Equal(v1.Id, plans.Visual.Id);
            var items = new PlanResolveService().FindEffectiveItems(item.ItemCode);
            Assert.Contains(items, e => e.InspectItemCode == "V001");

            // 新绑定仍只认已发布版本（两条命名空间口径分开）
            var ex = Assert.Throws<IqcBusinessException>(() => new PlanBindingService().Bind(
                [new PlanBindingChange { ItemCode = "M-CAT", Category = InspectPlan.CategoryVisual, PlanId = v1.Id }]));
            Assert.Contains("只有已发布版本", ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：指针指向草稿版本时拒绝建单，并指出未发布")]
    public void DraftPointer_IsRejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var draft = SeedPlan("PV", InspectPlan.CategoryVisual, "V001", status: "Draft");
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = draft.Id;
            category.Update();

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectivePlans(item.ItemCode));
            Assert.Contains("尚未发布", ex.Message);
            Assert.Contains("外观模板", ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：外观为硬必选——只配了尺寸/功能模板也拒绝建单")]
    public void MissingVisual_IsRejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dimension = SeedPlan("PD", InspectPlan.CategoryDimension, "D001");
            var function = SeedPlan("PF", InspectPlan.CategoryFunction, "F001");
            var (category, item) = SeedCategory();
            category.DefaultDimensionPlanId = dimension.Id;
            category.DefaultFunctionPlanId = function.Id;
            category.Update();

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectivePlans(item.ItemCode));
            Assert.Contains("外观", ex.Message);
            Assert.Contains("必检", ex.Message);
            Assert.Contains(category.Name, ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分类模板：分类停用只阻止新指派，既有料号继续按该分类默认解析")]
    public void DisabledCategory_BlocksNewAssignOnly()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var visual = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var (category, item) = SeedCategory();
            category.DefaultVisualPlanId = visual.Id;
            category.Update();

            // 停用分类
            new ItemCategoryService().SetEnable(category.Id, false);

            // 既有料号：仍能解析出分类默认模板
            var plans = new PlanResolveService().FindEffectivePlans(item.ItemCode);
            Assert.Equal(visual.Id, plans.Visual.Id);

            // 编辑既有料号且分类不变：不能被停用状态连坐
            var saved = new ItemCategoryService().SaveItem(new Services.Dtos.ItemMasterFormDto
            {
                Id = item.Id,
                ItemCode = item.ItemCode,
                ItemName = "改名后的物料",
                CategoryId = category.Id,
                Enable = true
            });
            Assert.Equal("改名后的物料", saved.ItemName);

            // 新指派：拒绝
            new ItemMaster { ItemCode = "M-CAT2", ItemName = "新料号", Enable = true }.Insert();
            var ex = Assert.Throws<IqcBusinessException>(() => new ItemCategoryService().AssignCategory("M-CAT2", category.Id));
            Assert.Contains("已停用", ex.Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
