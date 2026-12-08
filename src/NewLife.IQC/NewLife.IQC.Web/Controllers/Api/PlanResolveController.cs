using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;

using NewLife.Cube;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 检验方案解析辅助端点（Doc/18 P2）：建单配置阶段的缺规格预检。
/// </summary>
/// <remarks>
/// 与 <c>GET /api/inspect-plan</c> 的差别：本端点只回答「缺哪些测量项规格」，
/// 供就地补录面板在续录/继续检验场景下按需拉取；缺规格不抛异常（返回空清单 = 全部就绪）。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/plan-resolve")]
public class PlanResolveController : ControllerBase
{
    /// <summary>缺规格预检：列出该料号测量模板适用但规格表缺失/停用的测量项。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>缺规格清单与料号当前产品分类；料号或模板不存在返回 404/400。</returns>
    [HttpGet("missing-specs")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<MissingSpecResult> MissingSpecs([FromQuery] String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode))
            return BadRequest(new ApiError { Code = 400, Message = "料号(itemCode)不能为空" });

        try
        {
            return Ok(new PlanResolveService().FindMissingSpecs(itemCode));
        }
        catch (IqcBusinessException ex) when (ex.Message.Contains("不存在"))
        {
            return NotFound(new ApiError { Code = 404, Message = ex.Message });
        }
        catch (IqcBusinessException ex)
        {
            return BadRequest(new ApiError { Code = 400, Message = ex.Message });
        }
    }
}
