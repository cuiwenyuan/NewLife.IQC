using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 检验方案绑定维护接口（对应 Doc/04 端点 <c>/api/plan-binding</c>，供 Cube 运维页 <c>/Basics/InspectPlanBinding</c> 调用）。
/// </summary>
/// <remarks>
/// <para>
/// 方案是分类模板库（Doc/13）：外观/功能按产品族、测量按规格族复用，料号三槽位可例外覆盖，
/// 所有指针锁定具体版本行。本组端点做四件事——发布版本、料号三槽位绑定、族默认绑定、按版本换绑，
/// 业务约束全部在 <see cref="PlanBindingService"/> 里。
/// </para>
/// <para>
/// 权限统一要求 <see cref="IqcPermission.ConfigurePlan"/>（QE / 主管）：这是主数据配置动作，检验员与供应商不应触达。
/// </para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/plan-binding")]
public class PlanBindingController : ControllerBase
{
    private readonly PlanBindingService _service = new();

    /// <summary>
    /// 取方案库与全部料号的绑定现状（整屏数据）。
    /// </summary>
    /// <returns>方案列表 + 料号绑定列表。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<PlanBindingBoardDto> Get()
    {
        var plans = _service.GetPlans();
        var items = _service.GetItems();
        var counts = _service.CountBindings();

        // 方案版本 Id → 方案，供料号行回显「绑的是哪一版、那一版还能不能用」
        var planMap = plans.ToDictionary(e => e.Id);

        var dto = new PlanBindingBoardDto
        {
            ServerTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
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
            ProductFamilies = _service.GetProductFamilies().Select(f => new FamilyBindingDto
            {
                Id = f.Id,
                FamilyCode = f.FamilyCode,
                FamilyName = f.FamilyName,
                FamilyType = "Product",
                Visual = Slot(f.DefaultVisualPlanId, planMap),
                Function = Slot(f.DefaultFunctionPlanId, planMap)
            }).ToList(),
            SpecFamilies = _service.GetSpecFamilies().Select(f => new FamilyBindingDto
            {
                Id = f.Id,
                FamilyCode = f.FamilyCode,
                FamilyName = f.FamilyName,
                FamilyType = "Spec",
                Dimension = Slot(f.DefaultDimensionPlanId, planMap)
            }).ToList(),
            Items = items.Select(i => new ItemBindingDto
            {
                ItemCode = i.ItemCode,
                ItemName = i.ItemName,
                ProductFamilyId = i.ProductFamilyId,
                SpecFamilyId = i.SpecFamilyId,
                Visual = Slot(i.DefaultVisualPlanId, planMap),
                Function = Slot(i.DefaultFunctionPlanId, planMap),
                Dimension = Slot(i.DefaultDimensionPlanId, planMap),
                Enable = i.Enable
            }).ToList()
        };

        return Ok(dto);
    }

    /// <summary>
    /// 发布指定方案版本：本行置 <c>Published</c>，同编码的其它已发布版本自动置 <c>Freezed</c>。
    /// </summary>
    /// <param name="dto">要发布的方案版本。</param>
    /// <returns>被冻结的旧版本数量。</returns>
    [HttpPost("publish")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<PlanBindingResultDto> Publish([FromBody] PublishPlanDto dto)
    {
        if (dto == null || dto.PlanId <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "方案版本 Id 不能为空" });

        var operatorName = CurrentUserAccessor.GetOperatorName(HttpContext);
        var frozen = _service.Publish(dto.PlanId, operatorName);

        return Ok(new PlanBindingResultDto
        {
            Message = frozen > 0 ? $"已发布，同时冻结同编码旧版本 {frozen} 个" : "已发布",
            Changed = frozen
        });
    }

    /// <summary>
    /// 批量设置料号的默认方案（<c>planId=0</c> 表示解绑）；任一条不合法则整批不落库。
    /// </summary>
    /// <param name="dto">绑定变更集合。</param>
    /// <returns>实际变更的料号数。</returns>
    [HttpPost("bind")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<PlanBindingResultDto> Bind([FromBody] BindPlansDto dto)
    {
        if (dto?.Bindings == null || dto.Bindings.Count == 0)
            return BadRequest(new ApiError { Code = 400, Message = "没有要保存的绑定" });

        var changed = _service.Bind(dto.Bindings.Select(e => new PlanBindingChange
        {
            ItemCode = e.ItemCode,
            Category = e.Category,
            PlanId = e.PlanId
        }));

        return Ok(new PlanBindingResultDto
        {
            Message = changed > 0 ? $"已保存，变更 {changed} 个料号" : "没有变化（所选绑定与现状一致）",
            Changed = changed
        });
    }

    /// <summary>设置族默认模板（产品族：外观/功能；规格族：测量）。</summary>
    [HttpPost("family-default")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<PlanBindingResultDto> BindFamilyDefault([FromBody] BindFamilyDefaultDto dto)
    {
        if (dto == null || dto.FamilyId <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "族 Id 不能为空" });

        _service.BindFamilyDefault(dto.FamilyType, dto.FamilyId, dto.Category, dto.PlanId);
        return Ok(new PlanBindingResultDto
        {
            Message = dto.PlanId > 0 ? "族默认模板已更新" : "族默认模板已清空",
            Changed = 1
        });
    }

    /// <summary>
    /// 把当前指向某版本的料号与族默认整体换绑到目标版本（方案升级的落地动作）。
    /// </summary>
    /// <param name="dto">原版本与目标版本。</param>
    /// <returns>被换绑的料号数。</returns>
    [HttpPost("rebind")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<PlanBindingResultDto> Rebind([FromBody] RebindPlanDto dto)
    {
        if (dto == null || dto.FromPlanId <= 0 || dto.ToPlanId <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "原版本与目标版本都要指定" });

        var count = _service.Rebind(dto.FromPlanId, dto.ToPlanId);

        return Ok(new PlanBindingResultDto
        {
            Message = count > 0 ? $"已换绑 {count} 个料号" : "没有料号引用原版本，未做变更",
            Changed = count
        });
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

    /// <summary>状态原文转中文标签（页面对照展示）。</summary>
    private static String StatusText(String status) => status switch
    {
        PlanBindingService.StatusDraft => "草稿",
        PlanBindingService.StatusPublished => "已发布",
        PlanBindingService.StatusFreezed => "已冻结",
        _ => status ?? String.Empty
    };
}
