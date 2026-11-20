using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife.IQC.Entities;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>料号与检验方案版本的绑定变更意图。</summary>
/// <remarks>由「方案绑定」运维页提交；<see cref="PlanID"/> 为 0 表示解绑（料号不再配置默认方案）。</remarks>
public class PlanBindingChange
{
    /// <summary>料号（物料编码）。</summary>
    public String ItemCode { get; set; }

    /// <summary>目标方案版本行 ID；0 表示解绑。</summary>
    public Int32 PlanID { get; set; }
}

/// <summary>
/// 检验方案库的绑定维护：发布版本、料号绑定默认方案、按版本批量换绑。
/// </summary>
/// <remarks>
/// <para>
/// 方案已改为模板库（Doc/01 §FR-03-02d）：<see cref="InspectPlan"/> 脱离料号，绑定关系落在
/// <see cref="ItemMaster.DefaultPlanID"/> 上并**指向具体版本行**，因此版本由料号锁定，换版是显式动作。
/// 本服务把「发布」「绑定」「换版」三个动作收敛到一处，供 Cube 运维页（<c>/Basics/InspectPlanBinding</c>）
/// 与后续可能的批量导入共用，避免页面里直接写实体操作。
/// </para>
/// <para>
/// 约束：只有 <c>Published</c> 且启用的方案版本能被绑定；发布新版本时同编码的其它已发布版本自动置
/// <c>Freezed</c>，保证「一个方案编码同时只有一版可用」，避免默认方案随版本号漂移。
/// </para>
/// </remarks>
public class PlanBindingService
{
    #region 常量
    /// <summary>草稿状态。</summary>
    public const String StatusDraft = "Draft";

    /// <summary>已发布状态（可被料号引用）。</summary>
    public const String StatusPublished = "Published";

    /// <summary>已冻结状态（历史版本，只读）。</summary>
    public const String StatusFreezed = "Freezed";
    #endregion

    #region 查询
    /// <summary>取方案库全部版本（按编码、版本号倒序），供下拉与列表展示。</summary>
    /// <returns>方案版本列表。</returns>
    public IList<InspectPlan> GetPlans()
        => InspectPlan.FindAll().OrderBy(e => e.PlanCode).ThenByDescending(e => e.Version).ToList();

    /// <summary>取全部料号（含停用，绑定维护需要看到历史数据），按料号排序。</summary>
    /// <returns>料号列表。</returns>
    public IList<ItemMaster> GetItems()
        => ItemMaster.FindAll().OrderBy(e => e.ItemCode).ToList();

    /// <summary>统计每个方案版本被多少料号引用。</summary>
    /// <returns>键为方案版本 ID，值为引用该版本的料号数。</returns>
    public IDictionary<Int32, Int32> CountBindings()
        => ItemMaster.FindAll()
            .Where(e => e.DefaultPlanID > 0)
            .GroupBy(e => e.DefaultPlanID)
            .ToDictionary(g => g.Key, g => g.Count());
    #endregion

    #region 发布
    /// <summary>发布指定方案版本：本行置 <c>Published</c>，同编码的其它已发布版本置 <c>Freezed</c>。</summary>
    /// <param name="planID">方案版本行 ID。</param>
    /// <param name="publisher">发布人（取当前登录用户显示名，可为空）。</param>
    /// <returns>被冻结的旧版本数量。</returns>
    /// <exception cref="IqcBusinessException">方案不存在、已冻结、已停用或没有检验项。</exception>
    public Int32 Publish(Int32 planID, String publisher = null)
    {
        var plan = InspectPlan.FindByID(planID) ?? throw new IqcBusinessException($"检验方案 {planID} 不存在");

        if (plan.Status == StatusFreezed)
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 已冻结，不能重新发布；改动请新建版本");
        if (plan.Enable == false)
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 已停用，不能发布");

        // 空方案发布出去等于给料号绑了个「零检验项」，建单会被静默放行，故在此拦下
        var itemCount = InspectPlanItem.FindAllByPlanID(plan.ID).Count(e => e.IsApplicable != false);
        if (itemCount == 0)
            throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 没有适用的检验项，不能发布");

        var changes = new ChangeLogService();
        var planBefore = ChangeLogService.Snapshot(plan, ChangeLogService.ObjectInspectPlan);

        var dal = InspectPlan.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            // 同编码只保留一个 Published，否则按编码查方案会撞到旧版本
            var siblings = InspectPlan.FindAll(InspectPlan._.PlanCode == plan.PlanCode
                & InspectPlan._.Status == StatusPublished
                & InspectPlan._.ID != plan.ID);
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

            // 发布/冻结是方案生命周期里最需要追溯的一步，与业务写同事务落日志
            changes.Diff(ChangeLogService.ObjectInspectPlan, plan.ID.ToString(), planBefore, plan);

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
    /// <summary>批量设置料号的默认方案（<see cref="PlanBindingChange.PlanID"/> 为 0 表示解绑）。</summary>
    /// <param name="changes">绑定变更集合。</param>
    /// <returns>实际变更的料号数（值未变化的不计）。</returns>
    /// <exception cref="IqcBusinessException">料号不存在，或目标方案不可用。</exception>
    public Int32 Bind(IEnumerable<PlanBindingChange> changes)
    {
        if (changes == null) return 0;

        var list = changes.Where(e => e != null && !e.ItemCode.IsNullOrEmpty()).ToList();
        if (list.Count == 0) return 0;

        // 先整体校验再落库：批量提交里有一条不合法就整批不动，避免半套绑定
        var plans = new Dictionary<Int32, InspectPlan>();
        foreach (var change in list)
        {
            if (change.PlanID <= 0) continue;

            var plan = plans.TryGetValue(change.PlanID, out var cached) ? cached : InspectPlan.FindByID(change.PlanID);
            if (plan == null) throw new IqcBusinessException($"检验方案 {change.PlanID} 不存在");
            if (plan.Status != StatusPublished)
                throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 当前为 {plan.Status}，只有已发布版本才能被料号引用");
            if (plan.Enable == false)
                throw new IqcBusinessException($"方案 {plan.PlanCode} v{plan.Version} 已停用，不能绑定");

            plans[change.PlanID] = plan;
        }

        var items = new List<ItemMaster>();
        // 快照必须在改指针之前取：拿到实体就立刻记下来，否则 diff 永远比较不出变化
        var beforeMap = new Dictionary<String, IDictionary<String, String>>(StringComparer.OrdinalIgnoreCase);
        foreach (var change in list)
        {
            var item = ItemMaster.FindByItemCode(change.ItemCode)
                ?? throw new IqcBusinessException($"料号 {change.ItemCode} 不存在");
            beforeMap[item.ItemCode] = ChangeLogService.Snapshot(item, ChangeLogService.ObjectItemMaster);
            item.DefaultPlanID = change.PlanID > 0 ? change.PlanID : 0;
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
                // 绑定变更是「谁把料号从哪一版换到哪一版」的唯一线索，按料号逐条留痕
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

    /// <summary>把当前指向 <paramref name="fromPlanID"/> 的料号整体换绑到 <paramref name="toPlanID"/>（换版）。</summary>
    /// <param name="fromPlanID">原方案版本 ID。</param>
    /// <param name="toPlanID">目标方案版本 ID（须已发布且启用）。</param>
    /// <returns>被换绑的料号数。</returns>
    /// <exception cref="IqcBusinessException">版本参数非法，或目标版本不可用。</exception>
    public Int32 Rebind(Int32 fromPlanID, Int32 toPlanID)
    {
        if (fromPlanID <= 0 || toPlanID <= 0) throw new IqcBusinessException("换版需要同时指定原版本与目标版本");
        if (fromPlanID == toPlanID) throw new IqcBusinessException("原版本与目标版本相同，无需换版");

        var target = InspectPlan.FindByID(toPlanID) ?? throw new IqcBusinessException($"检验方案 {toPlanID} 不存在");
        if (target.Status != StatusPublished)
            throw new IqcBusinessException($"目标方案 {target.PlanCode} v{target.Version} 当前为 {target.Status}，请先发布再换版");
        if (target.Enable == false)
            throw new IqcBusinessException($"目标方案 {target.PlanCode} v{target.Version} 已停用，不能换绑");

        var items = ItemMaster.FindAll(ItemMaster._.DefaultPlanID == fromPlanID);
        if (items.Count == 0) return 0;

        var dal = ItemMaster.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var changes = new ChangeLogService();
            foreach (var item in items)
            {
                var before = ChangeLogService.Snapshot(item, ChangeLogService.ObjectItemMaster);
                item.DefaultPlanID = toPlanID;
                item.Update();
                changes.Diff(ChangeLogService.ObjectItemMaster, item.ItemCode, before, item);
            }

            dal.Commit();
        }
        catch
        {
            dal.Rollback();
            throw;
        }

        ClearCaches();

        return items.Count;
    }
    #endregion

    #region 辅助
    /// <summary>
    /// 清掉两张表的实体缓存。
    /// </summary>
    /// <remarks>
    /// <c>ItemMaster.FindByItemCode</c> / <c>InspectPlan.FindByID</c> 行数少时走实体缓存，
    /// 维护完主数据必须清缓存，否则 <c>InspectPlan.FindDefaultPublished</c> 会继续按旧的
    /// <c>DefaultPlanID</c> 匹配方案（表现为「改了绑定但仍按老方案建单」）。
    /// </remarks>
    private static void ClearCaches()
    {
        ItemMaster.Meta.Cache.Clear(null, true);
        InspectPlan.Meta.Cache.Clear(null, true);
    }
    #endregion
}
