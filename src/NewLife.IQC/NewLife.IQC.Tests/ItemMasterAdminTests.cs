using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Areas.Basics.Controllers;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 料号后台页的字段配置测试：列表用方案标题代替裸 Id、表单不给直接改指针的入口。
/// </summary>
/// <remarks>
/// <para>背景：分类模板化后 <c>ItemMaster.DefaultVisualPlanId</c> 等只是指向版本行的数字（Doc/19），
/// 后台若只显示这个数字，既看不出指向哪一版，也能绕过「只有已发布版本可绑定」的校验。</para>
/// <para>这里不启 Web 宿主，直接读控制器上受保护的静态字段集合（反射），守住「列换成标题」「表单藏掉指针」两条约束。</para>
/// </remarks>
public class ItemMasterAdminTests
{
    #region 夹具
    /// <summary>取控制器（或其基类）上的静态字段集合；Cube 把它声明为 protected static。</summary>
    private static FieldCollection GetFields(String propertyName)
    {
        for (var type = typeof(ItemMasterController); type != null && type != typeof(Object); type = type.BaseType)
        {
            var pi = type.GetProperty(propertyName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (pi != null) return pi.GetValue(null) as FieldCollection;
        }

        return null;
    }

    /// <summary>触发控制器静态构造（字段集合在其中被裁剪与追加）。</summary>
    private static void EnsureFields() => RuntimeHelpers.RunClassConstructor(typeof(ItemMasterController).TypeHandle);
    #endregion

    [Fact(DisplayName = "料号后台列表：默认方案显示「编码 v版本」，不再显示裸 Id")]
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

            EnsureFields();
            var list = GetFields("ListFields");
            Assert.NotNull(list);

            Assert.Null(list.GetField(nameof(ItemMaster.DefaultVisualPlanId)));
            var field = list.GetField(nameof(ItemMaster.VisualPlanTitle));
            Assert.NotNull(field);

            // 列表单元格取的就是这个值（Cube 用实体的索引器取字段值）
            var loaded = ItemMaster.FindByItemCode("M-1");
            Assert.Equal("P-MOTOR v2", loaded.VisualPlanTitle);
            Assert.Equal("P-MOTOR v2", loaded[nameof(ItemMaster.VisualPlanTitle)]);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "料号后台表单：新增/编辑都不提供直接改默认方案的入口")]
    public void FormFields_HidePlanPointer()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            EnsureFields();

            var add = GetFields("AddFormFields");
            var edit = GetFields("EditFormFields");
            Assert.NotNull(add);
            Assert.NotNull(edit);

            Assert.Null(add.GetField(nameof(ItemMaster.DefaultVisualPlanId)));
            Assert.Null(edit.GetField(nameof(ItemMaster.DefaultVisualPlanId)));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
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

            // 换版后标题跟着走（说明标签是即时解析，不是冗余存储）
            new NewLife.IQC.Services.PlanBindingService().Rebind(v1.Id, v2.Id);
            Assert.Equal("P-A v2", ItemMaster.FindByItemCode("M-1").VisualPlanTitle);

            // 指向已不存在的方案：给出「方案#Id」而不是空串，避免脏数据被当成「未配置」
            item.DefaultVisualPlanId = 9999;
            item.Update();
            Assert.Equal("方案#9999", ItemMaster.FindByItemCode("M-1").VisualPlanTitle);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
