using System;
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
/// 变更日志查询（FR-11）：谁在什么时候把哪个对象的哪个字段从什么改成了什么。
/// </summary>
/// <remarks>
/// <para>
/// 日志由 <see cref="ChangeLogService"/> 在几个关键动作里显式埋点写入（检验单提交与审核、方案发布、
/// 料号绑定、供应商联系人维护），不做全表 Hook —— 原因见该服务的类注释。
/// </para>
/// <para>
/// 权限取 <see cref="IqcPermission.ConfigurePlan"/>（管理员 / 主管 / QE）：审计数据面向管理视角，
/// 检验员日常不需要看别人的字段改动。
/// </para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/change-log")]
public class ChangeLogController : ControllerBase
{
    private const Int32 MaxPageSize = 200;
    private const Int32 DefaultDays = 7;
    private const Int32 MaxRangeDays = 366;

    /// <summary>分页查询变更日志。</summary>
    /// <param name="q">查询条件（时间窗口默认最近 7 天）。</param>
    /// <returns>按操作时间倒序的分页结果。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<PagedResult<ChangeLogItemDto>> Get([FromQuery] ChangeLogQueryDto q)
    {
        q ??= new ChangeLogQueryDto();

        var pageIndex = q.PageIndex < 1 ? 1 : q.PageIndex;
        var pageSize = q.PageSize < 1 ? 20 : (q.PageSize > MaxPageSize ? MaxPageSize : q.PageSize);

        var end = q.DateTo ?? DateTime.Now.AddDays(1);
        var start = q.DateFrom ?? end.AddDays(-DefaultDays);
        if (start >= end)
            return BadRequest(new ApiError { Code = 400, Message = "开始时间必须早于结束时间" });
        if ((end - start).TotalDays > MaxRangeDays)
            return BadRequest(new ApiError { Code = 400, Message = $"查询区间不能超过 {MaxRangeDays} 天，请缩小时间范围" });

        var list = new ChangeLogService().SearchPaged(q.ObjectType, q.ObjectId, q.FieldName, q.Operator,
            start, end, pageIndex, pageSize, out var total);

        return Ok(new PagedResult<ChangeLogItemDto>
        {
            Total = total,
            PageIndex = pageIndex,
            PageSize = pageSize,
            TotalPages = (Int32)Math.Ceiling((Double)total / pageSize),
            Items = list.Select(ToDto).ToList()
        });
    }

    /// <summary>取筛选项：可选对象类型与各类型的留痕字段（页面下拉用，避免前端硬编码）。</summary>
    /// <returns>对象类型与字段清单。</returns>
    [HttpGet("options")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<ChangeLogOptionsDto> Options()
    {
        var dto = new ChangeLogOptionsDto();
        foreach (var type in ChangeLogService.ObjectTypes())
        {
            dto.ObjectTypes.Add(type);
            dto.Fields[type] = ChangeLogService.FieldsOf(type).ToList();
        }

        return Ok(dto);
    }

    /// <summary>取单个对象的历史（详情页追溯用）。</summary>
    /// <param name="objectType">对象类型。</param>
    /// <param name="objectId">对象 Id。</param>
    /// <param name="take">最多返回条数，默认 50、上限 200。</param>
    /// <returns>变更记录，按时间倒序。</returns>
    [HttpGet("history")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<PagedResult<ChangeLogItemDto>> History(
        [FromQuery] String objectType, [FromQuery] String objectId, [FromQuery] Int32 take = 50)
    {
        if (objectType.IsNullOrWhiteSpace() || objectId.IsNullOrWhiteSpace())
            return BadRequest(new ApiError { Code = 400, Message = "objectType 与 objectId 都要指定" });

        if (take <= 0) take = 50;
        if (take > MaxPageSize) take = MaxPageSize;

        var list = new ChangeLogService().GetHistory(objectType, objectId, take);

        return Ok(new PagedResult<ChangeLogItemDto>
        {
            Total = list.Count,
            PageIndex = 1,
            PageSize = take,
            TotalPages = 1,
            Items = list.Select(ToDto).ToList()
        });
    }

    private static ChangeLogItemDto ToDto(ChangeLog e) => new()
    {
        Id = e.Id,
        ObjectType = e.ObjectType,
        ObjectId = e.ObjectId,
        FieldName = e.FieldName,
        OldValue = e.OldValue,
        NewValue = e.NewValue,
        Operator = e.Operator,
        OperateTime = e.OperateTime,
        Ip = e.Ip
    };
}
