using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NewLife.Cube;
using NewLife.Cube.ViewModels;
using NewLife.IQC.Web.Areas.Basics.Controllers;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// Cube 后台表单候选值守卫：方案类别/状态和明细类别必须是下拉，不允许再手打业务码。
/// </summary>
/// <remarks>
/// Cube 的 <c>/meta</c> 把 <c>DataField.DataSource</c> 委托转成 <c>dataSource</c> 字典，
/// 皮肤据此渲染本地下拉。这里直接断言字段上的委托与选项，不起宿主、不查库。
/// </remarks>
public class IqcFormFieldOptionsTests
{
    /// <summary>Cube 把字段集合声明为 protected static，测试用反射取。</summary>
    private static FieldCollection Fields<T>(String name)
        => (FieldCollection)typeof(T).GetProperty(name,
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.FlattenHierarchy)
            ?.GetValue(null);

    [Fact(DisplayName = "检验方案表单：类别与状态有候选值，发布人新增隐藏、编辑只读")]
    public void InspectPlan_FormOptions()
    {
        // 反射读继承来的静态属性不会触发子类静态构造，显式跑一次（真实请求由控制器实例化触发）
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(InspectPlanController).TypeHandle);
        var add = Fields<InspectPlanController>("AddFormFields");
        var edit = Fields<InspectPlanController>("EditFormFields");
        Assert.NotNull(add);
        Assert.NotNull(edit);

        var category = edit!.GetField("Category");
        Assert.NotNull(category?.DataSource);
        var options = category!.DataSource(null) as IDictionary;
        Assert.NotNull(options);
        Assert.Equal("外观", options!["Visual"]);
        Assert.Equal("尺寸", options["Dimension"]);
        Assert.Equal("功能", options["Function"]);

        var status = edit.GetField("Status");
        Assert.NotNull(status?.DataSource);
        Assert.Null(add!.GetField("Status")); // 新增默认草稿，不必手选
        Assert.Null(add.GetField("Publisher"));
        Assert.True(edit.GetField("Publisher")?.ReadOnly);
    }

    [Fact(DisplayName = "检验方案明细：类别/单位走本地字典，方案/检验项目/检具走远程 LOV")]
    public void InspectPlanLine_FormOptions()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(InspectPlanLineController).TypeHandle);
        var edit = Fields<InspectPlanLineController>("EditFormFields");
        Assert.NotNull(edit);

        foreach (var name in new[] { "Category", "Unit" })
            Assert.True(edit!.GetField(name)?.DataSource != null, $"{name} 未配置本地候选值");

        // 大数据量关联表必须是 LOV：有 lovCode 且没有本地 dataSource，否则本地字典会抢在 LOV 前面
        var remote = new Dictionary<String, String>
        {
            ["PlanId"] = "List.IQC.InspectPlan",
            ["InspectItemCode"] = "List.IQC.InspectItem",
            ["Equipment"] = "List.IQC.Gauge"
        };
        foreach (var item in remote)
        {
            var field = edit!.GetField(item.Key);
            Assert.True(field?.DataSource == null, $"{item.Key} 仍挂着本地数据源");
            Assert.Equal(item.Value, field?.LovCode);
        }

        var category = edit!.GetField("Category")!.DataSource(null) as IDictionary;
        Assert.NotNull(category);
        Assert.Equal("外观", category!["Visual"]);
    }

    [Fact(DisplayName = "检验方案明细列表：方案与检验项目用 LOV 显示名称，而不是裸 Id/编码")]
    public void InspectPlanLine_ListLov()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(InspectPlanLineController).TypeHandle);
        var list = Fields<InspectPlanLineController>("ListFields");
        Assert.NotNull(list);

        var plan = list!.GetField("PlanId");
        Assert.Equal("List.IQC.InspectPlan", plan?.LovCode);
        Assert.Equal("PlanName", plan?.ValueField);
        Assert.Equal("方案名称", plan?.DisplayName);

        var item = list!.GetField("InspectItemCode");
        Assert.Equal("List.IQC.InspectItem", item?.LovCode);
        Assert.Equal("InspectItemName", item?.ValueField);
        Assert.Equal("检验项目名称", item?.DisplayName);
    }
}
