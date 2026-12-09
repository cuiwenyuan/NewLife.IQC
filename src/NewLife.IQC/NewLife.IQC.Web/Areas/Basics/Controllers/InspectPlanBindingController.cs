using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Contracts;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>检验方案绑定运维页：维护「产品分类默认 → 料号例外」指针并发布/换版。</summary>
/// <remarks>
/// <para>菜单显示名用全称「检验方案绑定」（2026-12-08 用户拍板），与同级菜单「检验方案」「检验方案明细」同口径；
/// 数据库 <c>Menu.Name</c> 取自控制器名，不受显示名影响，权限串不漂。</para>
/// <para>页面由 IQC 自建皮肤承载（Doc/21）；业务约束全部在 <see cref="PlanBindingService"/>。</para>
/// <para>本页是主数据配置动作，整页口径沿用 <see cref="IqcPermission.ConfigurePlan"/>（QE / 主管）；
/// 检验员与供应商不应触达，故读写动作都挂同一权限点。</para>
/// </remarks>
[BasicsArea]
[Menu(66, true, Icon = "fa-link")]
[DisplayName("检验方案绑定")]
public class InspectPlanBindingController : IqcOpsController
{
    private readonly PlanBindingService _service = new();

    /// <summary>本页写操作涉及的业务权限点：方案绑定属于基础数据配置。</summary>
    protected override IqcPermission[] WritePermissions => [IqcPermission.ConfigurePlan];

    /// <summary>菜单入口：跳到皮肤 SPA 同名路由。</summary>
    /// <returns>重定向到 /Basics/InspectPlanBinding。</returns>
    [HttpGet]
    [EntityAuthorize]
    public ActionResult Index() => Redirect("/Basics/InspectPlanBinding");

    /// <summary>取方案库、产品分类默认与<b>当页</b>料号的绑定现状。</summary>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">页大小，默认 50、上限 200。</param>
    /// <param name="keyword">关键字，按 料号 / 名称 模糊（料号例外页签的搜索框）。</param>
    /// <param name="categoryId">限定产品分类；0 = 不限。</param>
    /// <returns>方案列表 + 产品分类默认 + 当页料号绑定 + 分页信息。</returns>
    /// <remarks>
    /// <para>整屏含发布者、绑定计数等配置信息，读也按配置权限把关，与迁移前的 /api/plan-binding 一致。</para>
    /// <para>2026-12-09 改为服务端分页：料号已到数千条，原先把全部料号（每个都带三个槽位对象）塞进一次响应，
    /// 页面直接「无响应」。方案库与产品分类仍是全量——它们是槽位解析与下拉字典要用的，量级在几百以内。</para>
    /// </remarks>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Board(
        [FromQuery] Int32 pageIndex = 1,
        [FromQuery] Int32 pageSize = DefaultPageSize,
        [FromQuery] String keyword = null,
        [FromQuery] Int32 categoryId = 0)
    {
        NormalizePaging(ref pageIndex, ref pageSize);

        var plans = _service.GetPlans();
        var items = ItemMaster.Finder.SearchPaged(keyword, false, false, categoryId, pageIndex, pageSize, out var total);
        var counts = _service.CountBindings();
        var planMap = plans.ToDictionary(e => e.Id);

        var dto = new PlanBindingBoardDto
        {
            ServerTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            TotalCount = total,
            PageIndex = pageIndex,
            PageSize = pageSize,
            Plans = plans.Select(p => new PlanOptionDto
            {
                Id = p.Id,
                PlanCode = p.PlanCode,
                Category = p.Category,
                Version = p.Version,
                Status = p.Status,
                StatusText = StatusText(p.Status),
                Available = p.Status == PlanBindingService.StatusPublished && p.Enable,
                Enable = p.Enable,
                BindingCount = counts.TryGetValue(p.Id, out var n) ? n : 0,
                Publisher = p.Publisher,
                UpdateTime = p.UpdateTime
            }).ToList(),
            Categories = ItemCategory.Finder.FindAllEnabled().Select(c => new CategoryBindingDto
            {
                Id = c.Id,
                Name = c.Name,
                Visual = Slot(c.DefaultVisualPlanId, planMap),
                Dimension = Slot(c.DefaultDimensionPlanId, planMap),
                Function = Slot(c.DefaultFunctionPlanId, planMap)
            }).ToList(),
            Items = items.Select(i => new ItemBindingDto
            {
                ItemCode = i.ItemCode,
                ItemName = i.ItemName,
                CategoryId = i.CategoryId,
                CategoryName = i.CategoryName,
                Visual = Slot(i.DefaultVisualPlanId, planMap),
                Function = Slot(i.DefaultFunctionPlanId, planMap),
                Dimension = Slot(i.DefaultDimensionPlanId, planMap),
                Enable = i.Enable
            }).ToList()
        };

        return Json(0, null, dto);
    }

    /// <summary>发布指定方案版本，同编码旧版自动冻结。</summary>
    /// <param name="dto">要发布的方案版本。</param>
    /// <returns>被冻结的旧版本数量。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Publish([FromBody] PublishPlanDto dto)
    {
        if (dto == null || dto.PlanId <= 0) return Json(400, "方案版本 Id 不能为空");

        var frozen = _service.Publish(dto.PlanId, OperatorName);
        return Json(0, frozen > 0 ? $"已发布，同时冻结同编码旧版本 {frozen} 个" : "已发布",
            new PlanBindingResultDto { Message = "已发布", Changed = frozen });
    }

    /// <summary>批量设置料号默认方案（planId=0 解绑）。</summary>
    /// <param name="dto">绑定变更集合。</param>
    /// <returns>实际变更的料号数。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Bind([FromBody] BindPlansDto dto)
    {
        if (dto?.Bindings == null || dto.Bindings.Count == 0) return Json(400, "没有要保存的绑定");

        var changed = _service.Bind(dto.Bindings.Select(e => new PlanBindingChange
        {
            ItemCode = e.ItemCode,
            Category = e.Category,
            PlanId = e.PlanId
        }));

        return Json(0, changed > 0 ? $"已保存，变更 {changed} 个料号" : "没有变化（所选绑定与现状一致）",
            new PlanBindingResultDto { Changed = changed });
    }

    /// <summary>把引用某版本的料号与产品分类默认整体换绑到目标版本。</summary>
    /// <param name="dto">原版本与目标版本。</param>
    /// <returns>被换绑的料号数。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Rebind([FromBody] RebindPlanDto dto)
    {
        if (dto == null || dto.FromPlanId <= 0 || dto.ToPlanId <= 0) return Json(400, "原版本与目标版本都要指定");

        var count = _service.Rebind(dto.FromPlanId, dto.ToPlanId);
        return Json(0, count > 0 ? $"已换绑 {count} 个料号" : "没有料号引用原版本，未做变更",
            new PlanBindingResultDto { Changed = count });
    }

    /// <summary>把模板 Id 解析为页面可用的槽位 DTO。</summary>
    private static SlotBindingDto Slot(Int32 planId, IDictionary<Int32, InspectPlan> planMap)
    {
        var plan = planId > 0 && planMap.TryGetValue(planId, out var found) ? found : null;
        return new SlotBindingDto
        {
            PlanId = planId,
            PlanLabel = plan?.Title ?? String.Empty,
            PlanStatus = plan?.Status ?? String.Empty,
            PlanAvailable = plan != null && plan.Status == PlanBindingService.StatusPublished && plan.Enable
        };
    }

    /// <summary>状态原文转中文标签。</summary>
    private static String StatusText(String status) => status switch
    {
        PlanBindingService.StatusDraft => "草稿",
        PlanBindingService.StatusPublished => "已发布",
        PlanBindingService.StatusFreezed => "已冻结",
        _ => status ?? String.Empty
    };
}
