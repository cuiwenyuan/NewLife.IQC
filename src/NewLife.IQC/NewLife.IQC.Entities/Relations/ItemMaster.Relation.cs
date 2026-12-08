using System;
using XCode;

namespace NewLife.IQC.Entities;

/// <summary>物料主数据上的只读展示属性（不落库、不参与查询与写入）。</summary>
/// <remarks>
/// <para>
/// 分类模板化后（Doc/13 v2.0）料号上是三个模板指针，并可由产品分类默认补齐；Cube 自动生成的列表页只有一串数字，
/// 看不出指向哪一版。本组属性按「料号例外 &gt; 产品分类默认」解析出「编码 v版本」（如 <c>PLAN-VIS v2</c>）供后台列表展示。
/// </para>
/// <para>
/// 为什么用只读计算属性而不是冗余列：标签是 <see cref="InspectPlan.PlanCode"/> 与 <see cref="InspectPlan.Version"/>
/// 的派生值，冗余落库就会在换版/改编码时漂移；<see cref="InspectPlan.FindById"/> 走单对象缓存，列表百来行也只多几次缓存命中。
/// </para>
/// <para>写入路径不存在：无 setter、无 <c>BindColumn</c>；改绑定仍走「检验方案绑定」页（校验发布状态、写后清缓存）。</para>
/// </remarks>
public partial class ItemMaster
{
    /// <summary>外观模板标题（只读，按料号例外或产品分类默认即时解析）。</summary>
    public String VisualPlanTitle => TitleOf(InspectPlan.ResolvePlanId(this, InspectPlan.CategoryVisual));

    /// <summary>功能模板标题（只读，按料号例外或产品分类默认即时解析）。</summary>
    public String FunctionPlanTitle => TitleOf(InspectPlan.ResolvePlanId(this, InspectPlan.CategoryFunction));

    /// <summary>测量模板标题（只读，按料号例外或产品分类默认即时解析）。</summary>
    public String DimensionPlanTitle => TitleOf(InspectPlan.ResolvePlanId(this, InspectPlan.CategoryDimension));

    private String TitleOf(Int32 planId)
    {
        if (planId <= 0) return String.Empty;

        var plan = InspectPlan.FindById(planId);
        return plan == null ? $"方案#{planId}" : plan.Title;
    }
}
