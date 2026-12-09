using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// Cube 后台表单的远程值集数据源（LOV 列表型，前端直连 + 服务端分页）。
/// </summary>
/// <remarks>
/// 2026-12-09：方案 / 检验项目 / 检具都会超过 200 条，静态 dataSource 装不下，
/// 因此改走 Cube 原生 LOV 机制：字段上挂 <c>LovCode</c>，这里用 <see cref="LovListAttribute"/>
/// 声明同名列表值集，皮肤弹窗按页拉取数据，关键字在 SQL 里过滤。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[DisplayName("表单值集选项")]
[Route("api/lov-options")]
public class LovOptionsController : ControllerBase
{
    /// <summary>页大小钳制：与 IqcOpsController 的 50/200 同口径，LOV 弹窗默认 10。</summary>
    private const Int32 MaxPageSize = 200;

    private static (Int32 PageNum, Int32 PageSize) Normalize(Int32 pageNum, Int32 pageSize)
    {
        if (pageNum < 1) pageNum = 1;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > MaxPageSize) pageSize = MaxPageSize;
        return (pageNum, pageSize);
    }

    /// <summary>
    /// 统一直连响应外层：皮肤 request 已解包一次，fetchLovListDataDirect 还会按 dataPath/totalPath 再取一层，
    /// 因此不能直接返回扁平的 { data, total }，否则 LOV 弹窗永远空表。
    /// </summary>
    private ActionResult OkLov(Object rows, Int32 total)
        => Ok(new
        {
            code = 0,
            message = String.Empty,
            data = new { data = rows, total },
            traceId = HttpContext.TraceIdentifier
        });

    /// <summary>检验方案选项（所属方案下拉）。</summary>
    /// <param name="keyword">方案编码关键字。</param>
    /// <param name="pageNum">页码。</param>
    /// <param name="pageSize">页大小。</param>
    /// <returns><c>{ data: [{ id, name, code, status }], total }</c>。</returns>
    [HttpGet("inspect-plans")]
    [LovList(
        LovCode = "List.IQC.InspectPlan",
        Name = "检验方案",
        RequestUrl = "/api/lov-options/inspect-plans",
        Method = "GET",
        Pageable = true,
        ValueField = "id",
        LabelField = "name",
        DataPath = "data",
        TotalPath = "total",
        PageNumField = "pageNum",
        PageSizeField = "pageSize",
        ProxyRequest = false,
        Columns = ["id:方案Id", "code:方案编码", "name:方案", "status:状态"],
        SearchFields = ["keyword:方案编码:input"])]
    public ActionResult InspectPlans([FromQuery] String keyword, [FromQuery] Int32 pageNum = 1, [FromQuery] Int32 pageSize = 10)
    {
        var (page, size) = Normalize(pageNum, pageSize);

        var list = InspectPlan.Finder.SearchPaged(keyword, page, size, out var total);
        var data = list.Select(e => new
        {
            id = e.Id,
            code = e.PlanCode,
            name = e.Title,
            status = e.Status
        }).ToList();
        return OkLov(data, total);
    }

    /// <summary>检验项目选项（检验项目编码下拉）。</summary>
    /// <param name="keyword">编码 / 名称关键字。</param>
    /// <param name="pageNum">页码。</param>
    /// <param name="pageSize">页大小。</param>
    /// <returns><c>{ data: [{ id, name, code }], total }</c>。</returns>
    [HttpGet("inspect-items")]
    [LovList(
        LovCode = "List.IQC.InspectItem",
        Name = "检验项目",
        RequestUrl = "/api/lov-options/inspect-items",
        Method = "GET",
        Pageable = true,
        ValueField = "id",
        LabelField = "name",
        DataPath = "data",
        TotalPath = "total",
        PageNumField = "pageNum",
        PageSizeField = "pageSize",
        ProxyRequest = false,
        Columns = ["id:项目编码", "name:项目名称"],
        SearchFields = ["keyword:编码或名称:input"])]
    public ActionResult InspectItems([FromQuery] String keyword, [FromQuery] Int32 pageNum = 1, [FromQuery] Int32 pageSize = 10)
    {
        var (page, size) = Normalize(pageNum, pageSize);

        var list = InspectItem.Finder.SearchPaged(keyword, page, size, out var total);
        var data = list.Select(e => new { id = e.InspectItemCode, name = $"{e.InspectItemCode} · {e.ItemName}" }).ToList();
        return OkLov(data, total);
    }

    /// <summary>检具选项（工具下拉）。</summary>
    /// <param name="keyword">编号 / 名称关键字。</param>
    /// <param name="pageNum">页码。</param>
    /// <param name="pageSize">页大小。</param>
    /// <returns><c>{ data: [{ id, name, code }], total }</c>。</returns>
    [HttpGet("gauges")]
    [LovList(
        LovCode = "List.IQC.Gauge",
        Name = "检具",
        RequestUrl = "/api/lov-options/gauges",
        Method = "GET",
        Pageable = true,
        ValueField = "id",
        LabelField = "name",
        DataPath = "data",
        TotalPath = "total",
        PageNumField = "pageNum",
        PageSizeField = "pageSize",
        ProxyRequest = false,
        Columns = ["id:量具编号", "name:量具名称"],
        SearchFields = ["keyword:编号或名称:input"])]
    public ActionResult Gauges([FromQuery] String keyword, [FromQuery] Int32 pageNum = 1, [FromQuery] Int32 pageSize = 10)
    {
        var (page, size) = Normalize(pageNum, pageSize);

        var list = Gauge.Finder.SearchPaged(keyword, page, size, out var total);
        var data = list.Select(e => new { id = e.GaugeCode, name = $"{e.GaugeCode} · {e.Name}" }).ToList();
        return OkLov(data, total);
    }
}
