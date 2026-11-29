using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>分类模板（外观/功能/测量）按族复用与汇总规则，见 Doc/19。</summary>
public class CategoryTemplateTests
{
    #region 夹具
    private static InspectPlan SeedPlan(String code, String category, String itemCode, String itemName = null, Int32 version = 1)
    {
        var plan = new InspectPlan
        {
            PlanCode = code,
            Category = category,
            Version = version,
            Status = PlanBindingService.StatusPublished,
            Enable = true
        };
        plan.Insert();

        if (!String.IsNullOrEmpty(itemCode))
        {
            if (InspectItemDict.FindByInspectItemCode(itemCode) == null)
                new InspectItemDict { InspectItemCode = itemCode, ItemName = itemName ?? itemCode, Category = category, Enable = true }.Insert();

            new InspectPlanItem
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

    private static (ProductFamily product, SpecFamily spec, ItemMaster item) SeedFamilies(String itemCode = "M-CAT")
    {
        var product = new ProductFamily { FamilyCode = "PF-1", FamilyName = "同类产品", Enable = true };
        product.Insert();
        var spec = new SpecFamily { FamilyCode = "SF-1", FamilyName = "同规格", Enable = true };
        spec.Insert();
        var item = new ItemMaster { ItemCode = itemCode, ItemName = "分类模板测试物料", ProductFamilyId = product.Id, SpecFamilyId = spec.Id, Enable = true };
        item.Insert();
        TestDb.SeedDimensionSpec(itemCode, "D001", 50m, 50.10m, 49.90m);
        return (product, spec, item);
    }
    #endregion

    [Fact(DisplayName = "分类模板：三槽位取族默认，汇总顺序为外观→测量→功能")]
    public void FamilyDefaults_ResolveAndMergeInOrder()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var visual = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var dimension = SeedPlan("PD", InspectPlan.CategoryDimension, "D001");
            var function = SeedPlan("PF", InspectPlan.CategoryFunction, "F001");
            var (product, spec, item) = SeedFamilies();
            product.DefaultVisualPlanId = visual.Id;
            product.DefaultFunctionPlanId = function.Id;
            product.Update();
            spec.DefaultDimensionPlanId = dimension.Id;
            spec.Update();

            var service = new PlanResolveService();
            var plans = service.FindEffectivePlans(item.ItemCode);
            Assert.Equal(visual.Id, plans.Visual.Id);
            Assert.Equal(dimension.Id, plans.Dimension.Id);
            Assert.Equal(function.Id, plans.Function.Id);

            var items = service.FindEffectiveItems(item.ItemCode);
            Assert.Equal(new[] { "V001", "D001", "F001" }, items.Select(e => e.InspectItemCode).ToArray());
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }

    [Fact(DisplayName = "分类模板：料号例外只覆盖外观，功能/测量仍取族默认")]
    public void ItemOverride_OnlyAffectsItsCategory()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var visualFamily = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var visualOverride = SeedPlan("PV2", InspectPlan.CategoryVisual, "V002", version: 2);
            var dimension = SeedPlan("PD", InspectPlan.CategoryDimension, "D001");
            var function = SeedPlan("PF", InspectPlan.CategoryFunction, "F001");
            var (product, spec, item) = SeedFamilies();
            product.DefaultVisualPlanId = visualFamily.Id;
            product.DefaultFunctionPlanId = function.Id;
            product.Update();
            spec.DefaultDimensionPlanId = dimension.Id;
            spec.Update();
            item.DefaultVisualPlanId = visualOverride.Id;
            item.Update();

            var plans = new PlanResolveService().FindEffectivePlans(item.ItemCode);
            Assert.Equal(visualOverride.Id, plans.Visual.Id);
            Assert.Equal(function.Id, plans.Function.Id);
            Assert.Equal(dimension.Id, plans.Dimension.Id);
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }

    [Fact(DisplayName = "分类模板：槽位为 0 表示该类不检，不生成该类检验项")]
    public void EmptySlot_MeansNoInspection()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var visual = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var function = SeedPlan("PF", InspectPlan.CategoryFunction, "F001");
            var (product, _, item) = SeedFamilies();
            product.DefaultVisualPlanId = visual.Id;
            product.DefaultFunctionPlanId = function.Id;
            product.Update();
            // 规格族未设测量模板 → 测量不检

            var service = new PlanResolveService();
            Assert.Null(service.FindEffectivePlans(item.ItemCode).Dimension);
            var items = service.FindEffectiveItems(item.ItemCode);
            Assert.Equal(2, items.Count);
            Assert.DoesNotContain(items, e => e.Category == InspectPlan.CategoryDimension);
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }

    [Fact(DisplayName = "分类模板：模板类别与槽位错配时拒绝建单并指出原因")]
    public void WrongCategory_IsRejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var wrong = SeedPlan("PX", InspectPlan.CategoryDimension, "D001");
            var (product, _, item) = SeedFamilies();
            product.DefaultVisualPlanId = wrong.Id;
            product.Update();

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectivePlans(item.ItemCode));
            Assert.Contains("应为 Visual", ex.Message);
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }

    [Fact(DisplayName = "分类模板：同类别同项目码重复时中断汇总，不静默覆盖")]
    public void DuplicateItemCode_IsRejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var familyVisual = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var overrideVisual = SeedPlan("PV2", InspectPlan.CategoryVisual, "V001", version: 2);
            // 同一方案内误插同项目码两行：汇总必须发现，不能静默落成两条检验项
            new InspectPlanItem
            {
                PlanId = overrideVisual.Id,
                InspectItemCode = "V001",
                Category = InspectPlan.CategoryVisual,
                IsApplicable = true
            }.Insert();
            var (product, _, item) = SeedFamilies();
            product.DefaultVisualPlanId = familyVisual.Id;
            product.Update();
            item.DefaultVisualPlanId = overrideVisual.Id;
            item.Update();

            var ex = Assert.Throws<IqcBusinessException>(() => new PlanResolveService().FindEffectiveItems(item.ItemCode));
            Assert.Contains("模板汇总冲突", ex.Message);
            Assert.Contains("V001", ex.Message);
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }

    [Fact(DisplayName = "分类模板：换版同时更新料号例外指针与族默认指针")]
    public void Rebind_UpdatesBothItemAndFamilyPointers()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var v1 = SeedPlan("PV", InspectPlan.CategoryVisual, "V001");
            var v2 = SeedPlan("PV", InspectPlan.CategoryVisual, "V002", version: 2);
            var (product, _, item) = SeedFamilies();
            product.DefaultVisualPlanId = v1.Id;
            product.Update();
            item.DefaultVisualPlanId = v1.Id;
            item.Update();

            var changed = new PlanBindingService().Rebind(v1.Id, v2.Id);

            Assert.Equal(2, changed);
            Assert.Equal(v2.Id, ProductFamily.FindById(product.Id).DefaultVisualPlanId);
            Assert.Equal(v2.Id, ItemMaster.FindByItemCode(item.ItemCode).DefaultVisualPlanId);
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }

    [Fact(DisplayName = "分类模板：族默认绑定拒绝跨类别（产品族不能绑测量模板）")]
    public void FamilyDefault_RejectsWrongCategory()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dimension = SeedPlan("PD", InspectPlan.CategoryDimension, "D001");
            var (product, _, _) = SeedFamilies();

            var ex = Assert.Throws<IqcBusinessException>(() =>
                new PlanBindingService().BindFamilyDefault("Product", product.Id, InspectPlan.CategoryDimension, dimension.Id));
            Assert.Contains("测量模板请绑定到规格族", ex.Message);
        }
        finally { if (File.Exists(dbPath)) File.Delete(dbPath); }
    }
}
