using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife.IQC.Entities;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>料号与分类模板版本的绑定变更意图。</summary>
/// <remarks>由「方案绑定」运维页提交；<see cref="PlanId"/> 为 0 表示清空该槽位（该类不检），
/// 唯一例外是外观槽位——外观为硬必选，清空会被 <see cref="PlanBindingService.Bind"/> 拒绝。</remarks>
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
/// 分类模板库的绑定维护：发布版本、料号三槽位绑定、产品分类默认绑定、按版本批量换版。
/// </summary>
/// <remarks>
/// <para>规则见 <c>Doc/13-产品分类与分类模板详细设计.md</c>：
/// 默认模板由产品分类承载，料号可逐类例外覆盖。所有指针均锁具体版本行，换版是显式动作。</para>
/// <para>两条口径分开：<b>新绑定</b>只认 <c>Published</c> 且启用的版本；<b>既有指针解析</b>（<c>PlanResolveService</c>）
/// 同时接受 <c>Freezed</c>，因此发布新版本冻结旧版本不会打断在线料号，换版仍是显式动作。</para>
/// </remarks>
public class PlanBindingService
{
    #region 常量
    /// <summary>草稿状态。</summary>
    public const String StatusDraft = InspectPlan.StatusDraft;

    /// <summary>已发布状态（可被新绑定）。</summary>
    public const String StatusPublished = InspectPlan.StatusPublished;

    /// <summary>已冻结状态（历史版本，既有指针仍可解析，不可新绑定）。</summary>
    public const String StatusFreezed = InspectPlan.StatusFreezed;
    #endregion

    #region 查询
    /// <summary>取全部方案版本（按编码、版本号倒序）。</summary>
    public IList<InspectPlan> GetPlans() => InspectPlan.FindAll().OrderBy(e => e.PlanCode).ThenByDescending(e => e.Version).ToList();

    /// <summary>取全部料号（含停用，绑定维护需要看到历史数据）。</summary>
    /// <remarks>
    /// ⚠️ 整表读取，<b>不要</b>用在列表页：料号已到数千条，列表必须走
    /// <see cref="ItemMaster.Finder.SearchPaged"/>（当页 + 总数）。本方法只服务于需要全量的场景（如批量换版校验）。
    /// </remarks>
    public IList<ItemMaster> GetItems() => ItemMaster.FindAll().OrderBy(e => e.ItemCode).ToList();

    /// <summary>统计每个方案版本被多少槽位引用（料号三槽位 + 产品分类默认）。</summary>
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
        foreach (var category in ItemCategory.FindAll())
        {
            Add(category.DefaultVisualPlanId);
            Add(category.DefaultDimensionPlanId);
            Add(category.DefaultFunctionPlanId);
        }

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

        var itemCount = InspectPlanLine.Finder.FindAllByPlanId(plan.Id).Count(e => e.IsApplicable != false);
        if (itemCount == 0)
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 没有适用的检验项，不能发布");

        var changes = new ChangeLogService();
        var planBefore = ChangeLogService.Snapshot(plan, ChangeLogService.ObjectInspectPlan);

        var dal = InspectPlan.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var siblings = InspectPlan.Finder.FindAllPublishedSiblings(plan.PlanCode, plan.Category, plan.Id);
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
    /// <summary>外观槽位不可清空时的统一提示（控制器与 <see cref="Bind"/> 共用同一句话）。</summary>
    public const String VisualRequiredMessage = "外观检验模板必选：料号外观槽位不可留空";

    /// <summary>批量设置料号指定类别的模板指针（<see cref="PlanBindingChange.PlanId"/> 为 0 表示清空；外观槽位不允许清空）。</summary>
    /// <remarks>
    /// 2026-12-09 规范审计修正：「外观硬必选」原先只在料号维护页的控制器里拦，
    /// 而 <c>/Basics/InspectPlanBinding</c> 走同一个服务却能清空外观，要到建单时才由
    /// <see cref="PlanResolveService"/> 报错。不变量收在本方法：分类默认模板仍允许留空（料号可逐类覆盖），
    /// 料号级外观槽位一经绑定就必须有值。
    /// </remarks>
    /// <returns>实际变更的料号数（值未变化的不计）。</returns>
/// <exception cref="IqcBusinessException">料号级外观槽位被清空、方案不存在、未发布/已停用、类别与槽位不匹配、料号不存在。</exception>
    /// <example>
    /// 检验员在料号维护页把外观模板从「分类默认」改为指定版本；清空外观槽位会被拒：
    /// <code>
    /// var changed = new PlanBindingService().Bind(
    /// [
    ///     new PlanBindingChange { ItemCode = "M-001", Category = InspectPlan.CategoryVisual, PlanId = plan.Id },
    ///     new PlanBindingChange { ItemCode = "M-002", Category = InspectPlan.CategoryDimension, PlanId = 0 },  // 清空尺寸槽位合法
    /// ]);
    /// // 若传 CategoryVisual + PlanId = 0 → IqcBusinessException(PlanBindingService.VisualRequiredMessage)
    /// </code>
    /// </example>
    public Int32 Bind(IEnumerable<PlanBindingChange> changes)
    {
        if (changes == null) return 0;

        var list = changes.Where(e => e != null && !e.ItemCode.IsNullOrEmpty()).ToList();
        if (list.Count == 0) return 0;

        var plans = new Dictionary<Int32, InspectPlan>();
        foreach (var change in list)
        {
            var category = NormalizeCategory(change.Category);
            if (change.PlanId <= 0)
            {
                // 外观是硬必选（Doc/13）：允许把槽位清空等于留下一个建单必炸的料号
                if (category == InspectPlan.CategoryVisual) throw new IqcBusinessException(VisualRequiredMessage);

                continue;
            }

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

        // 同一料号可能一次改多个槽位（外观 + 尺寸…）。必须按料号聚合成一个实体、只快照一次改前值：
        // 原实现逐条 FindByItemCode + Snapshot + Add，后一条会覆盖前一条的 beforeMap，且实体缓存让
        // 两条 change 拿到同一实例——第二次快照记的是「已改过」的值，Diff 丢失改前值，变更日志错乱。
        var items = new List<ItemMaster>();
        var beforeMap = new Dictionary<String, IDictionary<String, String>>(StringComparer.OrdinalIgnoreCase);
        var itemByCode = new Dictionary<String, ItemMaster>(StringComparer.OrdinalIgnoreCase);
        foreach (var change in list)
        {
            var code = change.ItemCode.Trim();
            if (!itemByCode.TryGetValue(code, out var item))
            {
                item = ItemMaster.FindByItemCode(code)
                    ?? throw new IqcBusinessException($"料号 {change.ItemCode} 不存在");
                itemByCode[code] = item;
                // 快照必须在任何 SetSlot 之前取一次：该料号所有槽位变更共用这一份改前值
                beforeMap[item.ItemCode] = ChangeLogService.Snapshot(item, ChangeLogService.ObjectItemMaster);
                items.Add(item);
            }
            SetSlot(item, NormalizeCategory(change.Category), change.PlanId);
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

    #endregion

    #region 换版
    /// <summary>把指向 <paramref name="fromPlanId"/> 的料号槽位与产品分类默认整体换绑到 <paramref name="toPlanId"/>。</summary>
    /// <returns>被换绑的槽位数（含产品分类默认）。</returns>
/// <exception cref="IqcBusinessException">未同时给出原版本与目标版本、两者相同、任一不存在、目标未发布或已停用、类别不同。</exception>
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
            foreach (var category in ItemCategory.FindAll())
            {
                if (from.Category == InspectPlan.CategoryVisual && category.DefaultVisualPlanId == fromPlanId)
                { category.DefaultVisualPlanId = toPlanId; category.Update(); changed++; }
                else if (from.Category == InspectPlan.CategoryDimension && category.DefaultDimensionPlanId == fromPlanId)
                { category.DefaultDimensionPlanId = toPlanId; category.Update(); changed++; }
                else if (from.Category == InspectPlan.CategoryFunction && category.DefaultFunctionPlanId == fromPlanId)
                { category.DefaultFunctionPlanId = toPlanId; category.Update(); changed++; }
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
        ItemCategory.Meta.Cache.Clear(null, true);
    }
    #endregion
}
