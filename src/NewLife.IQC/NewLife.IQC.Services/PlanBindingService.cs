using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife.IQC.Entities;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>料号与分类模板版本的绑定变更意图。</summary>
/// <remarks>由「方案绑定」运维页提交；<see cref="PlanId"/> 为 0 表示清空该槽位（该类不检）。</remarks>
public class PlanBindingChange
{
    /// <summary>料号（物料编码）。</summary>
    public String ItemCode { get; set; }

    /// <summary>模板类别：Visual / Function / Dimension。</summary>
    public String Category { get; set; }

    /// <summary>目标方案版本行 Id；0 表示清空该槽位。</summary>
    public Int32 PlanId { get; set; }
}

/// <summary>
/// 分类模板库的绑定维护：发布版本、料号三槽位绑定、族默认绑定、按版本批量换版。
/// </summary>
/// <remarks>
/// <para>规则见 <c>Doc/19-分类模板与族复用详细设计.md</c>：外观/功能按产品族复用、测量按规格族复用；
/// 料号可逐类例外覆盖。所有指针均锁具体版本行，换版是显式动作。</para>
/// <para>约束：只有 <c>Published</c> 且启用的方案版本能被引用；发布新版本时同编码同类别的其它已发布版本自动 <c>Freezed</c>。</para>
/// </remarks>
public class PlanBindingService
{
    #region 常量
    /// <summary>草稿状态。</summary>
    public const String StatusDraft = "Draft";

    /// <summary>已发布状态（可被引用）。</summary>
    public const String StatusPublished = "Published";

    /// <summary>已冻结状态（历史版本，只读）。</summary>
    public const String StatusFreezed = "Freezed";
    #endregion

    #region 查询
    /// <summary>取全部方案版本（按编码、版本号倒序）。</summary>
    public IList<InspectPlan> GetPlans() => InspectPlan.FindAll().OrderBy(e => e.PlanCode).ThenByDescending(e => e.Version).ToList();

    /// <summary>取全部料号（含停用，绑定维护需要看到历史数据）。</summary>
    public IList<ItemMaster> GetItems() => ItemMaster.FindAll().OrderBy(e => e.ItemCode).ToList();

    /// <summary>取全部产品族。</summary>
    public IList<ProductFamily> GetProductFamilies() => ProductFamily.FindAll().OrderBy(e => e.FamilyCode).ToList();

    /// <summary>取全部规格族。</summary>
    public IList<SpecFamily> GetSpecFamilies() => SpecFamily.FindAll().OrderBy(e => e.FamilyCode).ToList();

    /// <summary>统计每个方案版本被多少槽位引用（料号三槽位 + 族默认）。</summary>
    public IDictionary<Int32, Int32> CountBindings()
    {
        var counts = new Dictionary<Int32, Int32>();
        void Add(Int32 id)
        {
            if (id <= 0) return;
            counts.TryGetValue(id, out var n);
            counts[id] = n + 1;
        }

        foreach (var item in ItemMaster.FindAll())
        {
            Add(item.DefaultVisualPlanId);
            Add(item.DefaultFunctionPlanId);
            Add(item.DefaultDimensionPlanId);
        }
        foreach (var family in ProductFamily.FindAll())
        {
            Add(family.DefaultVisualPlanId);
            Add(family.DefaultFunctionPlanId);
        }
        foreach (var family in SpecFamily.FindAll()) Add(family.DefaultDimensionPlanId);

        return counts;
    }
    #endregion

    #region 发布
    /// <summary>发布指定方案版本：本行置 <c>Published</c>，同编码同类别的其它已发布版本置 <c>Freezed</c>。</summary>
    /// <param name="planId">方案版本行 Id。</param>
    /// <param name="publisher">发布人（取当前登录用户显示名，可为空）。</param>
    /// <returns>被冻结的旧版本数量。</returns>
    /// <exception cref="IqcBusinessException">方案不存在、已冻结、已停用、类别非法或没有检验项。</exception>
    public Int32 Publish(Int32 planId, String publisher = null)
    {
        var plan = InspectPlan.FindById(planId) ?? throw new IqcBusinessException($"检验方案 {planId} 不存在");

        if (plan.Status == StatusFreezed)
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 已冻结，不能重新发布；改动请新建版本");
        if (plan.Enable == false)
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 已停用，不能发布");
        if (!IsValidCategory(plan.Category))
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 的类别 {plan.Category} 非法，必须是 Visual/Function/Dimension 之一");

        var itemCount = InspectPlanItem.FindAllByPlanId(plan.Id).Count(e => e.IsApplicable != false);
        if (itemCount == 0)
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 没有适用的检验项，不能发布");

        var changes = new ChangeLogService();
        var planBefore = ChangeLogService.Snapshot(plan, ChangeLogService.ObjectInspectPlan);

        var dal = InspectPlan.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var siblings = InspectPlan.FindAll(InspectPlan.Col.PlanCode == plan.PlanCode
                & InspectPlan.Col.Category == plan.Category
                & InspectPlan.Col.Status == StatusPublished
                & InspectPlan.Col.Id != plan.Id);
            var frozen = 0;
            foreach (var sibling in siblings)
            {
                sibling.Status = StatusFreezed;
                sibling.Update();
                frozen++;
            }

            plan.Status = StatusPublished;
            if (!publisher.IsNullOrEmpty()) plan.Publisher = publisher;
            plan.Update();

            changes.Diff(ChangeLogService.ObjectInspectPlan, plan.Id.ToString(), planBefore, plan);
            dal.Commit();
            ClearCaches();
            return frozen;
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }
    #endregion

    #region 绑定
    /// <summary>批量设置料号指定类别的模板指针（<see cref="PlanBindingChange.PlanId"/> 为 0 表示清空）。</summary>
    /// <returns>实际变更的料号数（值未变化的不计）。</returns>
    public Int32 Bind(IEnumerable<PlanBindingChange> changes)
    {
        if (changes == null) return 0;

        var list = changes.Where(e => e != null && !e.ItemCode.IsNullOrEmpty()).ToList();
        if (list.Count == 0) return 0;

        var plans = new Dictionary<Int32, InspectPlan>();
        foreach (var change in list)
        {
            var category = NormalizeCategory(change.Category);
            if (change.PlanId <= 0) continue;

            var plan = plans.TryGetValue(change.PlanId, out var cached) ? cached : InspectPlan.FindById(change.PlanId);
            if (plan == null) throw new IqcBusinessException($"检验方案 {change.PlanId} 不存在");
            if (plan.Status != StatusPublished)
                throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 当前为 {plan.Status}，只有已发布版本才能被引用");
            if (plan.Enable == false)
                throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 已停用，不能绑定");
            if (!String.Equals(plan.Category, category, StringComparison.OrdinalIgnoreCase))
                throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 类别为 {plan.Category}，不能绑定到 {category} 槽位");

            plans[change.PlanId] = plan;
        }

        var items = new List<ItemMaster>();
        var beforeMap = new Dictionary<String, IDictionary<String, String>>(StringComparer.OrdinalIgnoreCase);
        foreach (var change in list)
        {
            var item = ItemMaster.FindByItemCode(change.ItemCode)
                ?? throw new IqcBusinessException($"料号 {change.ItemCode} 不存在");
            beforeMap[item.ItemCode] = ChangeLogService.Snapshot(item, ChangeLogService.ObjectItemMaster);
            SetSlot(item, NormalizeCategory(change.Category), change.PlanId);
            items.Add(item);
        }

        var changed = 0;
        var dal = ItemMaster.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var changeLog = new ChangeLogService();
            foreach (var item in items)
            {
                if (item.Update() > 0)
                {
                    changed++;
                    beforeMap.TryGetValue(item.ItemCode, out var before);
                    changeLog.Diff(ChangeLogService.ObjectItemMaster, item.ItemCode, before, item);
                }
            }
            dal.Commit();
        }
        catch
        {
            dal.Rollback();
            throw;
        }

        ClearCaches();
        return changed;
    }

    /// <summary>设置族默认模板指针。<paramref name="familyType"/> 为 <c>Product</c> 或 <c>Spec</c>。</summary>
    /// <returns>是否发生变更。</returns>
    public Boolean BindFamilyDefault(String familyType, Int32 familyId, String category, Int32 planId)
    {
        var categoryName = NormalizeCategory(category);
        if (String.Equals(familyType, "Product", StringComparison.OrdinalIgnoreCase))
        {
            if (categoryName == InspectPlan.CategoryDimension)
                throw new IqcBusinessException("产品族只能设置外观/功能模板，测量模板请绑定到规格族");
            var family = ProductFamily.FindById(familyId) ?? throw new IqcBusinessException($"产品族 {familyId} 不存在");
            ValidatePlan(planId, categoryName);
            family.DefaultVisualPlanId = categoryName == InspectPlan.CategoryVisual ? planId : family.DefaultVisualPlanId;
            family.DefaultFunctionPlanId = categoryName == InspectPlan.CategoryFunction ? planId : family.DefaultFunctionPlanId;
            family.Update();
        }
        else if (String.Equals(familyType, "Spec", StringComparison.OrdinalIgnoreCase))
        {
            if (categoryName != InspectPlan.CategoryDimension)
                throw new IqcBusinessException("规格族只能设置测量模板");
            var family = SpecFamily.FindById(familyId) ?? throw new IqcBusinessException($"规格族 {familyId} 不存在");
            ValidatePlan(planId, categoryName);
            family.DefaultDimensionPlanId = planId;
            family.Update();
        }
        else throw new IqcBusinessException($"族类型 {familyType} 非法，必须是 Product 或 Spec");

        ClearCaches();
        return true;
    }
    #endregion

    #region 换版
    /// <summary>把指向 <paramref name="fromPlanId"/> 的料号槽位与族默认整体换绑到 <paramref name="toPlanId"/>。</summary>
    /// <returns>被换绑的槽位数（含族默认）。</returns>
    public Int32 Rebind(Int32 fromPlanId, Int32 toPlanId)
    {
        if (fromPlanId <= 0 || toPlanId <= 0) throw new IqcBusinessException("换版需要同时指定原版本与目标版本");
        if (fromPlanId == toPlanId) throw new IqcBusinessException("原版本与目标版本相同，无需换版");

        var from = InspectPlan.FindById(fromPlanId) ?? throw new IqcBusinessException($"检验方案 {fromPlanId} 不存在");
        var target = InspectPlan.FindById(toPlanId) ?? throw new IqcBusinessException($"检验方案 {toPlanId} 不存在");
        if (target.Status != StatusPublished)
            throw new IqcBusinessException($"目标方案 {target.PlanCode} v{target.Version} 当前为 {target.Status}，请先发布再换版");
        if (target.Enable == false)
            throw new IqcBusinessException($"目标方案 {target.PlanCode} v{target.Version} 已停用，不能换绑");
        if (!String.Equals(from.Category, target.Category, StringComparison.OrdinalIgnoreCase))
            throw new IqcBusinessException($"换版必须同类：原版本类别 {from.Category}，目标类别 {target.Category}");

        var changed = 0;
        var dal = ItemMaster.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var changes = new ChangeLogService();
            foreach (var item in ItemMaster.FindAll())
            {
                var before = ChangeLogService.Snapshot(item, ChangeLogService.ObjectItemMaster);
                var slot = SlotOf(item, from.Category);
                if (slot != fromPlanId) continue;
                SetSlot(item, from.Category, toPlanId);
                item.Update();
                changes.Diff(ChangeLogService.ObjectItemMaster, item.ItemCode, before, item);
                changed++;
            }
            foreach (var family in ProductFamily.FindAll())
            {
                if (from.Category == InspectPlan.CategoryVisual && family.DefaultVisualPlanId == fromPlanId)
                { family.DefaultVisualPlanId = toPlanId; family.Update(); changed++; }
                else if (from.Category == InspectPlan.CategoryFunction && family.DefaultFunctionPlanId == fromPlanId)
                { family.DefaultFunctionPlanId = toPlanId; family.Update(); changed++; }
            }
            if (from.Category == InspectPlan.CategoryDimension)
            {
                foreach (var family in SpecFamily.FindAll())
                {
                    if (family.DefaultDimensionPlanId != fromPlanId) continue;
                    family.DefaultDimensionPlanId = toPlanId;
                    family.Update();
                    changed++;
                }
            }
            dal.Commit();
        }
        catch
        {
            dal.Rollback();
            throw;
        }

        ClearCaches();
        return changed;
    }
    #endregion

    #region 辅助
    private static void ValidatePlan(Int32 planId, String category)
    {
        if (planId <= 0) return;
        var plan = InspectPlan.FindById(planId) ?? throw new IqcBusinessException($"检验方案 {planId} 不存在");
        if (plan.Status != StatusPublished) throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 未发布，不能绑定");
        if (plan.Enable == false) throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 已停用，不能绑定");
        if (!String.Equals(plan.Category, category, StringComparison.OrdinalIgnoreCase))
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 类别为 {plan.Category}，不能绑定到 {category} 槽位");
    }

    private static void SetSlot(ItemMaster item, String category, Int32 planId)
    {
        if (category == InspectPlan.CategoryVisual) item.DefaultVisualPlanId = planId;
        else if (category == InspectPlan.CategoryFunction) item.DefaultFunctionPlanId = planId;
        else item.DefaultDimensionPlanId = planId;
    }

    private static Int32 SlotOf(ItemMaster item, String category)
        => category == InspectPlan.CategoryVisual ? item.DefaultVisualPlanId
            : category == InspectPlan.CategoryFunction ? item.DefaultFunctionPlanId
            : item.DefaultDimensionPlanId;

    private static Boolean IsValidCategory(String category)
        => category == InspectPlan.CategoryVisual || category == InspectPlan.CategoryFunction || category == InspectPlan.CategoryDimension;

    private static String NormalizeCategory(String category)
        => String.IsNullOrEmpty(category) ? InspectPlan.CategoryVisual
            : IsValidCategory(category) ? category
            : throw new IqcBusinessException($"模板类别 {category} 非法，必须是 Visual/Function/Dimension");

    /// <summary>清掉主数据与方案库实体缓存；不清理会表现为「改了绑定但仍按旧模板建单」。</summary>
    public static void ClearCaches()
    {
        ItemMaster.Meta.Cache.Clear(null, true);
        InspectPlan.Meta.Cache.Clear(null, true);
        ProductFamily.Meta.Cache.Clear(null, true);
        SpecFamily.Meta.Cache.Clear(null, true);
    }
    #endregion
}
