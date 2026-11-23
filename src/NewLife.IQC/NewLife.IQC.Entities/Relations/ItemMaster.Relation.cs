using System;
using XCode;

namespace NewLife.IQC.Entities;

/// <summary>物料主数据上的只读展示属性（不落库、不参与查询与写入）。</summary>
/// <remarks>
/// <para>
/// 方案模板化后（Doc/01 §FR-03-02d）料号上只存方案版本行 Id，Cube 自动生成的列表页因此只有一串数字，
/// 看不出指向哪一版。本属性按指针即时解析出「编码 v版本」（如 <c>P-MOTOR v2</c>）供后台列表展示。
/// </para>
/// <para>
/// 为什么用只读计算属性而不是冗余列：标签是 <see cref="InspectPlan.PlanCode"/> 与 <see cref="InspectPlan.Version"/>
/// 的派生值，冗余落库就会在换版/改编码时漂移；<see cref="InspectPlan.FindById"/> 走单对象缓存，列表百来行也只多几次缓存命中。
/// </para>
/// <para>写入路径不存在：无 setter、无 <c>BindColumn</c>；改绑定仍走「方案绑定」页（校验发布状态、写后清缓存）。</para>
/// </remarks>
public partial class ItemMaster
{
    /// <summary>默认检验方案标题（只读，按 <see cref="DefaultPlanId"/> 即时解析）。</summary>
    /// <remarks>未配置方案时返回空串，指针指向已删除的方案时返回 <c>方案#Id</c>，便于发现脏数据。</remarks>
    public String DefaultPlanTitle
    {
        get
        {
            if (DefaultPlanId <= 0) return String.Empty;

            var plan = InspectPlan.FindById(DefaultPlanId);
            return plan == null ? $"方案#{DefaultPlanId}" : plan.Title;
        }
    }
}
