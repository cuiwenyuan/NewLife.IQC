using System;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>产品分类服务契约（Doc/13 v2.0）：CRUD、改名级联、模板绑定校验与指派。</summary>
public class ItemCategoryTests
{
    [Fact(DisplayName = "产品分类：新建、重名拒绝、改名级联刷新料号冗余名")]
    public void Save_Rename_CascadesItemCategoryName()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var service = new ItemCategoryService();
            var category = service.Save(new ItemCategorySaveDto { Name = "  精密结构件  ", Enable = true });
            Assert.Equal("精密结构件", category.Name);

            new ItemMaster { ItemCode = "M-C1", ItemName = "测试件", Enable = true }.Insert();
            service.AssignCategory("M-C1", category.Id);
            Assert.Equal("精密结构件", ItemMaster.Finder.FindByCode("M-C1").CategoryName);

            var ex = Assert.Throws<IqcBusinessException>(() =>
                service.Save(new ItemCategorySaveDto { Name = "精密结构件", Enable = true }));
            Assert.Contains("已存在", ex.Message);

            service.Save(new ItemCategorySaveDto { Id = category.Id, Name = "精密件", Enable = true });
            Assert.Equal("精密件", ItemMaster.Finder.FindByCode("M-C1").CategoryName);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "产品分类：默认模板绑定只收已发布且类别匹配，0 清空")]
    public void BindPlans_ValidatesPublishedAndCategory()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var category = new ItemCategory { Name = "分类A", Enable = true };
            category.Insert();
            var visual = new InspectPlan
            {
                PlanCode = "PV", Category = InspectPlan.CategoryVisual, Version = 1,
                Status = PlanBindingService.StatusPublished, Enable = true
            };
            visual.Insert();
            var dimension = new InspectPlan
            {
                PlanCode = "PD", Category = InspectPlan.CategoryDimension, Version = 1,
                Status = PlanBindingService.StatusDraft, Enable = true
            };
            dimension.Insert();

            var service = new ItemCategoryService();
            var ex = Assert.Throws<IqcBusinessException>(() => service.BindPlans(new ItemCategoryPlanDto
            {
                Id = category.Id, VisualPlanId = visual.Id, DimensionPlanId = dimension.Id
            }));
            Assert.Contains("未发布", ex.Message);

            var saved = service.BindPlans(new ItemCategoryPlanDto
            {
                Id = category.Id, VisualPlanId = visual.Id, DimensionPlanId = 0, FunctionPlanId = 0
            });
            Assert.Equal(visual.Id, saved.DefaultVisualPlanId);
            Assert.Equal(0, saved.DefaultDimensionPlanId);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "产品分类：指派只写启用分类，0 取消分类；停用分类不可指派")]
    public void AssignCategory_RequiresEnabledCategory()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var enabled = new ItemCategory { Name = "启用分类", Enable = true };
            enabled.Insert();
            var disabled = new ItemCategory { Name = "停用分类", Enable = false };
            disabled.Insert();
            new ItemMaster { ItemCode = "M-C2", ItemName = "测试件", Enable = true }.Insert();

            var service = new ItemCategoryService();
            var ex = Assert.Throws<IqcBusinessException>(() => service.AssignCategory("M-C2", disabled.Id));
            Assert.Contains("已停用", ex.Message);

            service.AssignCategory("M-C2", enabled.Id);
            Assert.Equal(enabled.Id, ItemMaster.Finder.FindByCode("M-C2").CategoryId);

            service.AssignCategory("M-C2", 0);
            var cleared = ItemMaster.Finder.FindByCode("M-C2");
            Assert.Equal(0, cleared.CategoryId);
            Assert.Equal(String.Empty, cleared.CategoryName);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "产品分类：冗余名刷新修复手工改库造成的不一致")]
    public void RefreshAllNames_RepairsDriftedNames()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var category = new ItemCategory { Name = "标准分类", Enable = true };
            category.Insert();
            new ItemMaster
            {
                ItemCode = "M-C3", ItemName = "测试件", CategoryId = category.Id,
                CategoryName = "旧名称", Enable = true
            }.Insert();

            var result = new ItemCategoryService().RefreshAllNames();
            Assert.Equal(1, result.Updated);
            Assert.Equal("标准分类", ItemMaster.Finder.FindByCode("M-C3").CategoryName);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "产品分类：服务不提供物理删除，引用只能停用")]
    public void NoHardDelete_MethodExists()
    {
        var methods = typeof(ItemCategoryService).GetMethods()
            .Where(m => m.Name.Contains("Delete", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.Empty(methods);
    }
}
