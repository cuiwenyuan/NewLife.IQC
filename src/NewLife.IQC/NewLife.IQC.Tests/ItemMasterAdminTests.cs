using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Areas.Basics.Controllers;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 料号维护页契约（Doc/13 v2.0 §5.2，用户选 a）：自建 IQC 皮肤页，不再使用 Cube 自动表单。
/// </summary>
/// <remarks>
/// <para>列表里的三个模板标题由 <see cref="ItemMaster.VisualPlanTitle"/> 等只读关联属性即时解析，
/// 不落库、不显示裸 Id；模板槽位仍由「检验方案绑定」校验发布状态与类别。</para>
/// </remarks>
public class ItemMasterAdminTests
{
    [Fact(DisplayName = "料号维护列表：默认方案显示「编码 v版本」，不再显示裸 Id")]
    public void ListFields_ShowPlanTitleInsteadOfId()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = new InspectPlan { PlanCode = "P-MOTOR", Version = 2, Status = "Published", Enable = true };
            plan.Insert();
            var item = new ItemMaster { ItemCode = "M-1", ItemName = "直流电机", Enable = true };
            item.Insert();
            item.DefaultVisualPlanId = plan.Id;
            item.Update();

            var loaded = ItemMaster.FindByItemCode("M-1");
            Assert.Equal("P-MOTOR v2", loaded.VisualPlanTitle);
            Assert.Equal("P-MOTOR v2", loaded[nameof(ItemMaster.VisualPlanTitle)]);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "料号维护页：自建皮肤控制器不再暴露 Cube 自动表单字段集合")]
    public void ItemMasterPage_UsesSelfBuiltSkin()
    {
        Assert.Equal(typeof(IqcOpsController), typeof(ItemMasterController).BaseType);

        var fieldCollections = typeof(ItemMasterController)
            .GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy)
            .Where(p => p.PropertyType.Name == "FieldCollection")
            .ToArray();
        Assert.Empty(fieldCollections);
    }

    [Fact(DisplayName = "方案标题：未配置为空、换绑后即时变化、指向已删方案时给出脏数据提示")]
    public void PlanTitle_ResolvesFromPointer()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var v1 = new InspectPlan { PlanCode = "P-A", Version = 1, Status = "Published", Enable = true };
            v1.Insert();
            var v2 = new InspectPlan { PlanCode = "P-A", Version = 2, Status = "Published", Enable = true };
            v2.Insert();

            var item = new ItemMaster { ItemCode = "M-1", ItemName = "物料", Enable = true };
            item.Insert();
            Assert.Equal("", item.VisualPlanTitle);

            item.DefaultVisualPlanId = v1.Id;
            item.Update();
            Assert.Equal("P-A v1", ItemMaster.FindByItemCode("M-1").VisualPlanTitle);

            new NewLife.IQC.Services.PlanBindingService().Rebind(v1.Id, v2.Id);
            Assert.Equal("P-A v2", ItemMaster.FindByItemCode("M-1").VisualPlanTitle);

            item.DefaultVisualPlanId = 9999;
            item.Update();
            Assert.Equal("方案#9999", ItemMaster.FindByItemCode("M-1").VisualPlanTitle);
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
