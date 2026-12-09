using System;
using System.ComponentModel;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>
/// 料号维护页（Doc/13 v2.0 §5.2，用户选 a：自建 IQC 皮肤新页）。
/// </summary>
/// <remarks>
/// <para>不再是 Cube 自动生成的表单：产品分类与三张模板要「点选 + 必选阻断 + 只列已发布」，
/// Cube 通用表单做不出来。本控制器只跳 SPA 并提供 JSON，页面在 <c>views/Basics/ItemMaster/</c>，
/// 业务 SPA 另有同数据的「料号分类与模板」页（<c>/item-master</c>）供检验员日常维护。</para>
/// <para>权限（2026-12-08 用户拍板放宽）：基础字段、分类指派与<b>料号级模板绑定</b> = <see cref="IqcPermission.EnterResult"/>；
/// 分类级默认模板仍属 <see cref="IqcPermission.ConfigurePlan"/>，因为它一改影响整类料号。
/// 每次绑定都会写 <c>ChangeLog</c>，检验员自改可追溯。</para>
/// </remarks>
[BasicsArea]
[Menu(60, true, Icon = "fa-cubes")]
[DisplayName("物料主数据")]
public class ItemMasterController : IqcOpsController
{
    private readonly ItemCategoryService _categories = new();
    private readonly PlanBindingService _binding = new();

    /// <summary>本页写操作涉及的业务权限点。</summary>
    protected override IqcPermission[] WritePermissions => [IqcPermission.EnterResult, IqcPermission.ConfigurePlan];

    /// <summary>菜单入口：跳到皮肤 SPA 同名路由。</summary>
    /// <returns>重定向到 /Basics/ItemMaster。</returns>
    [HttpGet]
    [EntityAuthorize]
    public ActionResult Index() => Redirect("/Basics/ItemMaster");

    /// <summary>取料号当页、产品分类选项与已发布模板选项。</summary>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">页大小，默认 50、上限 200。</param>
    /// <param name="keyword">关键字，按 料号 / 名称 / 分类名 模糊。</param>
    /// <param name="onlyUncategorized">只看未分类。</param>
    /// <param name="onlyMissingVisual">只看缺外观模板。</param>
    /// <returns>当页料号 + 总数与两个缺口计数 + 选项。</returns>
    /// <remarks>
    /// <para>2026-12-09 改为服务端分页：料号已到数千条，原先把整表塞进一次响应，
    /// 浏览器要渲染上万行 DOM，页面直接「无响应」。现在只回当页（默认 50），
    /// 关键字与两个筛选条件也下沉到 SQL，前端不再整表过滤。</para>
    /// <para>分类与模板选项仍是全量——它们是下拉与槽位解析要用的字典，几十到几百条，不构成瓶颈。</para>
    /// </remarks>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult Board(
        [FromQuery] Int32 pageIndex = 1,
        [FromQuery] Int32 pageSize = DefaultPageSize,
        [FromQuery] String keyword = null,
        [FromQuery] Boolean onlyUncategorized = false,
        [FromQuery] Boolean onlyMissingVisual = false)
    {
        NormalizePaging(ref pageIndex, ref pageSize);

        var items = ItemMaster.Finder.SearchPaged(keyword, onlyUncategorized, onlyMissingVisual, 0, pageIndex, pageSize, out var total);
        var categories = ItemCategory.Finder.FindAllEnabled().Select(e => new { e.Id, e.Name }).ToList();

        // 方案标题批量解析：料号上的槽位可能指向已冻结/停用的历史版本，前端拿「已发布候选池」去反查会显示成 #123。
        // 这里按「料号例外 → 分类默认」两级解析后回带标题（含 方案#id 脏数据兜底），前端直接显示即可；
        // 三个字典一次查完，避免每行 3 次 FindById 的 N+1。
        var allPlans = InspectPlan.FindAll();
        var planTitles = allPlans.ToDictionary(e => e.Id, e => e.Title);
        var categoryPlans = ItemCategory.FindAll()
            .ToDictionary(e => e.Id, e => (Visual: e.DefaultVisualPlanId, Dimension: e.DefaultDimensionPlanId, Function: e.DefaultFunctionPlanId));

        String SlotTitle(ItemMaster item, Int32 own, Int32 categoryDefault)
        {
            var planId = own > 0 ? own : categoryDefault;
            if (planId <= 0) return String.Empty;
            return planTitles.TryGetValue(planId, out var title) ? title : $"方案#{planId}";
        }

        var plans = allPlans
            .Where(e => e.Status == PlanBindingService.StatusPublished && e.Enable)
            .OrderBy(e => e.PlanCode).ThenByDescending(e => e.Version)
            .Select(e => new { e.Id, e.PlanCode, e.Category, e.Version, Title = e.Title })
            .ToList();

        return Json(0, null, new
        {
            Items = items.Select(e => new
            {
                e.Id,
                e.ItemCode,
                e.ItemName,
                e.Specification,
                e.Unit,
                e.DefaultSupplierCode,
                // LN 物料组编码：ERP/OA 同步下发、后台只读展示（2026-12-09 用户拍板——信息重要，不让改但得看得见）
                e.ItemGroup,
                e.CategoryId,
                e.CategoryName,
                e.DefaultVisualPlanId,
                e.DefaultDimensionPlanId,
                e.DefaultFunctionPlanId,
                // 已解析的标题：冻结版本也能显示「PV v2」，指向已删方案时显示「方案#12」
                VisualPlanTitle = SlotTitle(e, e.DefaultVisualPlanId, categoryPlans.TryGetValue(e.CategoryId, out var cp) ? cp.Visual : 0),
                DimensionPlanTitle = SlotTitle(e, e.DefaultDimensionPlanId, categoryPlans.TryGetValue(e.CategoryId, out var cp2) ? cp2.Dimension : 0),
                FunctionPlanTitle = SlotTitle(e, e.DefaultFunctionPlanId, categoryPlans.TryGetValue(e.CategoryId, out var cp3) ? cp3.Function : 0),
                e.Enable
            }).ToList(),
            TotalCount = total,
            PageIndex = pageIndex,
            PageSize = pageSize,
            UncategorizedCount = ItemMaster.Finder.CountUncategorized(),
            MissingVisualCount = ItemMaster.Finder.CountMissingVisual(),
            Categories = categories,
            Plans = plans,
            CanBindPlans = HasIqcPermission(IqcPermission.EnterResult)
        });
    }

    /// <summary>新建/更新料号基础字段与产品分类（分类为表单必选）。</summary>
    /// <param name="dto">表单提交体。</param>
    /// <returns>保存后的料号 Id。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult Save([FromBody] ItemMasterFormDto dto)
    {
        if (dto == null || String.IsNullOrWhiteSpace(dto.ItemCode)) return Json(400, "料号必填");
        if (dto.CategoryId <= 0) return Json(400, "产品分类必选，请先到「产品分类」页维护分类");

        var entity = _categories.SaveItem(dto);
        return Json(0, "已保存", new { entity.Id, entity.ItemCode });
    }

    /// <summary>设置料号三张模板槽位（外观为表单必选；0 = 该类不检）。</summary>
    /// <param name="dto">绑定变更集合。</param>
    /// <returns>实际变更的料号数。</returns>
    /// <remarks>
    /// <para>校验「只有已发布且类别匹配」在 <see cref="PlanBindingService.Bind"/> 内完成。</para>
    /// <para>权限为「录入检验结果」级（2026-12-08 拍板）：检验员最清楚本料号该检什么，
    /// 料号级模板只影响该料号，且 <c>PlanBindingService.Bind</c> 每次都写 <c>ChangeLog</c>，事后可追溯。</para>
    /// </remarks>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult BindPlans([FromBody] BindPlansDto dto)
    {
        if (dto?.Bindings == null || dto.Bindings.Count == 0) return Json(400, "没有要保存的绑定");
        // 服务层才是外观必选的最终判据；这里提前拦一次只为给出运维页惯用的 {code,message} 报文
        if (dto.Bindings.Any(e => e.Category == InspectPlan.CategoryVisual && e.PlanId <= 0))
            return Json(400, PlanBindingService.VisualRequiredMessage);

        var changed = _binding.Bind(dto.Bindings.Select(e => new PlanBindingChange
        {
            ItemCode = e.ItemCode,
            Category = e.Category,
            PlanId = e.PlanId
        }));

        return Json(0, changed > 0 ? $"已保存，变更 {changed} 个料号" : "没有变化",
            new PlanBindingResultDto { Changed = changed });
    }

    /// <summary>停用/启用料号。</summary>
    /// <param name="dto">料号 Id 与目标状态。</param>
    /// <returns>操作结果。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult Toggle([FromBody] ItemToggleDto dto)
    {
        if (dto == null || dto.Id <= 0) return Json(400, "料号 Id 不能为空");

        var item = ItemMaster.FindById(dto.Id);
        if (item == null) return Json(404, "料号不存在");

        item.Enable = dto.Enable;
        item.Update();
        PlanBindingService.ClearCaches();
        return Json(0, dto.Enable ? "已启用" : "已停用");
    }
}

/// <summary>料号启停请求体。</summary>
public class ItemToggleDto
{
    /// <summary>料号记录 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>目标状态。</summary>
    public Boolean Enable { get; set; }
}
