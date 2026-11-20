using System;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 工作台汇总接口（对应 Doc/04 §4.1 首页卡片与工作台标签页）。
/// </summary>
/// <remarks>
/// <para>
/// 只提供「待办类」数字，列表数据复用既有 <c>GET /api/inspection-order?status=…</c>，
/// 免得为同一批单据再开一套分页查询与筛选规则（两套口径迟早会打架）。
/// </para>
/// <para>
/// 权限取 <see cref="IqcPermission.EnterResult"/>：工作台是检验员每天开工看的页面，
/// 数字本身不含敏感判定细节，明细仍在查询页/报告页受各自权限约束。
/// </para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/workbench")]
public class WorkbenchController : ControllerBase
{
    /// <summary>
    /// 取工作台汇总数字：待检 / 检验中 / 草稿 / 待审核 / 本周不合格 / 待发送报告。
    /// </summary>
    /// <returns>汇总数字与服务器时间。</returns>
    [HttpGet("summary")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<WorkbenchSummaryDto> Summary()
    {
        var sum = new WorkbenchService().GetSummary(DateTime.Now);

        return Ok(new WorkbenchSummaryDto
        {
            Pending = sum.Pending,
            InProgress = sum.InProgress,
            Draft = sum.Draft,
            Review = sum.Review,
            WeekReject = sum.WeekReject,
            UnsentReport = sum.UnsentReport,
            ServerTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        });
    }
}
