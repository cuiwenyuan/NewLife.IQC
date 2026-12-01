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
using XCode.Membership;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 接口调用日志查询与重放（FR-09-02，内部管理员使用）。
/// </summary>
/// <remarks>
/// <para>日志由 <see cref="ApiLogAttribute"/> 在外部接口调用时自动写入，本控制器只负责查询与重放。</para>
/// <para>重放执行的是同一段 Service / Biz 业务代码（进程内调用，不走 HTTP 回环），
/// 因此重放不会绕过任何业务规则；新日志以 <c>IsReplay=true</c> + <c>SourceLogId</c> 形成重放链。</para>
/// <para>全部端点要求 <see cref="IqcPermission.SystemAdmin"/>：日志含调用方入参与 IP，属运维敏感数据。</para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/integration-log")]
public class IntegrationLogController : ControllerBase
{
    private const Int32 MaxPageSize = 200;
    private const Int32 DefaultDays = 7;
    private const Int32 MaxRangeDays = 90;

    /// <summary>分页查询接口调用日志。</summary>
    /// <param name="q">查询条件（时间窗口默认最近 7 天，最长 90 天）。</param>
    /// <returns>按调用时间倒序的日志分页。</returns>
    /// <remarks>列表不统计每条记录的重放次数，避免 N+1 查询；重放链在详情端点返回。</remarks>
    [HttpGet]
    [IqcPermission(IqcPermission.SystemAdmin)]
    public ActionResult<PagedResult<IntegrationLogItemDto>> Get([FromQuery] IntegrationLogQueryDto q)
    {
        q ??= new IntegrationLogQueryDto();

        var pageIndex = q.PageIndex < 1 ? 1 : q.PageIndex;
        var pageSize = q.PageSize < 1 ? 20 : (q.PageSize > MaxPageSize ? MaxPageSize : q.PageSize);

        // 日志表增长快，必须有时间窗口；未给时默认最近 7 天，给超范围直接拒绝而不是悄悄裁剪。
        var end = q.DateTo ?? DateTime.Now.AddDays(1);
        var start = q.DateFrom ?? end.AddDays(-DefaultDays);
        if (start >= end)
            return BadRequest(new ApiError { Code = 400, Message = "开始时间必须早于结束时间" });
        if ((end - start).TotalDays > MaxRangeDays)
            return BadRequest(new ApiError { Code = 400, Message = $"查询区间不能超过 {MaxRangeDays} 天，请缩小时间范围" });

        var list = ApiLog.SearchPaged(q.ApiName, q.AppId, q.Path, q.Result, start, end, q.IsReplay,
            pageIndex, pageSize, out var total);

        return Ok(new PagedResult<IntegrationLogItemDto>
        {
            Total = total,
            PageIndex = pageIndex,
            PageSize = pageSize,
            TotalPages = (Int32)Math.Ceiling((Double)total / pageSize),
            Items = list.Select(ToDto).ToList()
        });
    }

    /// <summary>查询单条日志详情，含其重放链。</summary>
    /// <param name="id">日志编号。</param>
    /// <returns>日志主体 + 重放记录。</returns>
    [HttpGet("{id:long}")]
    [IqcPermission(IqcPermission.SystemAdmin)]
    public ActionResult<IntegrationLogDetailDto> GetById(Int64 id)
    {
        var log = ApiLog.FindById(id);
        if (log == null) return NotFound(new ApiError { Code = 404, Message = $"接口日志 {id} 不存在" });

        var replays = ApiLog.FindReplays(log.Id);

        return Ok(new IntegrationLogDetailDto
        {
            Log = ToDto(log),
            Replays = replays.Select(ToDto).ToList()
        });
    }

    /// <summary>重放指定日志请求。</summary>
    /// <param name="id">原始日志编号。</param>
    /// <returns>重放结果与新日志编号。</returns>
    /// <remarks>
    /// 允许重放已成功的调用（便于对账补数），每次重放都会新增一条带 <c>SourceLogId</c> 的日志。
    /// 未保存完整入参（GET 之外且超限、或历史数据）的记录返回 409。
    /// </remarks>
    [HttpPost("{id:long}/replay")]
    [IqcPermission(IqcPermission.SystemAdmin)]
    public ActionResult<IntegrationLogReplayResultDto> Replay(Int64 id)
    {
        var log = ApiLog.FindById(id);
        if (log == null) return NotFound(new ApiError { Code = 404, Message = $"接口日志 {id} 不存在" });

        // 操作人只用于留痕；通过宿主无关的 CurrentUserAccessor 取，避免业务层直接依赖魔方类型。
        var user = CurrentUserAccessor.Get(HttpContext);
        var outcome = new IntegrationReplayService().Replay(log, user?.Name);

        var dto = new IntegrationLogReplayResultDto
        {
            SourceLogId = log.Id,
            NewLogId = outcome.NewLogId,
            Success = outcome.Success,
            StatusCode = outcome.StatusCode,
            Message = outcome.Message
        };

        // 不可重放（入参缺失/不支持该路径）属请求前置条件不满足，返回 409 而不是 200。
        if (outcome.StatusCode == 409) return Conflict(dto);

        return Ok(dto);
    }

    private static IntegrationLogItemDto ToDto(ApiLog log) => new()
    {
        Id = log.Id,
        ApiName = log.ApiName,
        RequestPath = log.RequestPath,
        HttpMethod = log.HttpMethod,
        AppId = log.AppId,
        CallerIp = log.CallerIp,
        CallTime = log.CallTime,
        ElapsedMs = log.ElapsedMs,
        Result = log.Result,
        StatusCode = log.StatusCode,
        IsReplay = log.IsReplay,
        SourceLogId = log.SourceLogId,
        Operator = log.Operator,
        RequestBody = log.RequestBody,
        ResponseBody = log.ResponseBody,
        CanReplay = CanReplay(log)
    };

    /// <summary>判断该日志是否可重放：GET 用查询串，其余必须有完整入参原文。</summary>
    private static Boolean CanReplay(ApiLog log)
    {
        if (log == null) return false;

        var path = IntegrationReplayService.GetPath(log.RequestPath);
        switch (path)
        {
            case IntegrationReplayService.PathResults:
                return true;
            case IntegrationReplayService.PathSuppliers:
            case IntegrationReplayService.PathItemMasters:
            case IntegrationReplayService.PathCancelReceipt:
                return !String.IsNullOrEmpty(log.ReplayPayload);
            default:
                return false;
        }
    }
}
