using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>量具台账只读端点（Doc/19，C-6）。</summary>
/// <remarks>
/// 检验录入页检具下拉数据源 + 台账统计条；台账维护走 Cube 后台「量具台账」（Menu 71）。
/// 提交端的校准有效期硬拦截在 <c>InspectionOrderSubmitService.Validate</c>（权威口径），本端点只做展示与预提示。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/gauge")]
public class GaugeController : ControllerBase
{
    /// <summary>检具下拉数据源：启用且在用的量具，按编号升序，带校准状态（前端标红/标黄）。</summary>
    /// <returns>选项集合；台账为空返回空数组，下拉退化成手输（与改造前等价）。</returns>
    [HttpGet("options")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<IList<GaugeOptionDto>> GetOptions() => Ok(new GaugeService().GetOptions());

    /// <summary>台账统计条（Doc/19 决议③）：在用 / 30 天内到期 / 已过期。</summary>
    /// <remarks>权限用 <c>ConfigurePlan</c>（后台基础数据域，与尺寸规格统计条同口径）。</remarks>
    [HttpGet("stats")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<GaugeStatsDto> GetStats() => Ok(new GaugeService().GetStats());
}
