using System;
using System.Globalization;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 统计分析接口（对应 Doc/12 P1-4 / FR-10）：按时间、供应商、物料的批次合格率。
/// </summary>
/// <remarks>
/// <para>
/// 口径全部下沉到 <see cref="StatisticsService"/>（只统计已出结论批次、特采计入不合格、按创建时间归期），
/// 本控制器只做参数解析与区间保护，避免前端换一种传参就把口径改掉。
/// </para>
/// <para>权限取 <see cref="IqcPermission.ViewReport"/>：统计是管理视角，供应商角色不应看到全厂合格率。</para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/stats")]
public class StatisticsController : ControllerBase
{
    /// <summary>统计区间上限（天）。超过直接拒绝，避免一条请求扫全表。</summary>
    private const Int32 MaxRangeDays = 366;

    /// <summary>
    /// 取统计概览：总体指标 + 时间趋势 + 供应商 TopN + 物料 TopN。
    /// </summary>
    /// <param name="dateFrom">起始日期 yyyy-MM-dd；省略则取截止日前 30 天。</param>
    /// <param name="dateTo">截止日期 yyyy-MM-dd；省略则取今天。</param>
    /// <param name="dimension">时间维度 day / week / month，默认 day。</param>
    /// <param name="top">排行榜条数 1~50，默认 10。</param>
    /// <returns>统计概览。</returns>
    [HttpGet("overview")]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult<StatsOverviewDto> Overview(
        [FromQuery] String dateFrom, [FromQuery] String dateTo,
        [FromQuery] String dimension, [FromQuery] Int32 top = 10)
    {
        var error = ResolveRange(dateFrom, dateTo, out var from, out var to);
        if (error != null) return BadRequest(error);

        var overview = new StatisticsService().GetOverview(from, to, dimension, top);

        return Ok(new StatsOverviewDto
        {
            DateFrom = overview.DateFrom.ToString("yyyy-MM-dd"),
            DateTo = overview.DateTo.ToString("yyyy-MM-dd"),
            Dimension = overview.Dimension,
            Summary = new StatsSummaryDto
            {
                Total = overview.Summary.Total,
                Judged = overview.Summary.Judged,
                Accept = overview.Summary.Accept,
                Reject = overview.Summary.Reject,
                Concession = overview.Summary.Concession,
                AcceptRate = overview.Summary.AcceptRate,
                RejectRate = overview.Summary.RejectRate,
                Recheck = overview.Summary.Recheck
            },
            Trend = overview.Trend.Select(e => new TrendPointDto
            {
                Period = e.Period,
                Total = e.Total,
                Accept = e.Accept,
                Reject = e.Reject,
                Concession = e.Concession,
                AcceptRate = e.AcceptRate
            }).ToList(),
            BySupplier = overview.BySupplier.Select(e => new RankItemDto
            {
                Code = e.Code,
                Name = e.Name,
                Total = e.Total,
                Accept = e.Accept,
                Reject = e.Reject,
                Concession = e.Concession,
                AcceptRate = e.AcceptRate
            }).ToList(),
            ByItem = overview.ByItem.Select(e => new RankItemDto
            {
                Code = e.Code,
                Name = e.Name,
                Total = e.Total,
                Accept = e.Accept,
                Reject = e.Reject,
                Concession = e.Concession,
                AcceptRate = e.AcceptRate
            }).ToList()
        });
    }

    /// <summary>
    /// 缺陷类型 Pareto + 关键项不合格 Top N（对应 Doc/12 C-11，依赖 C-2 落库的 <c>DefectRecord.DefectCode</c>）。
    /// </summary>
    /// <param name="dateFrom">起始日期 yyyy-MM-dd；省略则取截止日前 30 天。</param>
    /// <param name="dateTo">截止日期 yyyy-MM-dd；省略则取今天。</param>
    /// <param name="top">Pareto 与关键项的条数 1~50，默认 10。</param>
    /// <returns>缺陷分析结果。</returns>
    [HttpGet("defect-pareto")]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult<DefectAnalysisDto> DefectPareto(
        [FromQuery] String dateFrom, [FromQuery] String dateTo, [FromQuery] Int32 top = 10)
    {
        var error = ResolveRange(dateFrom, dateTo, out var from, out var to);
        if (error != null) return BadRequest(error);

        var analysis = new StatisticsService().GetDefectAnalysis(from, to, top);

        return Ok(new DefectAnalysisDto
        {
            DateFrom = analysis.DateFrom.ToString("yyyy-MM-dd"),
            DateTo = analysis.DateTo.ToString("yyyy-MM-dd"),
            JudgedOrders = analysis.JudgedOrders,
            TotalDefects = analysis.TotalDefects,
            CodedDefects = analysis.CodedDefects,
            UncodedDefects = analysis.UncodedDefects,
            UncodedRate = analysis.UncodedRate,
            DefectKinds = analysis.DefectKinds,
            ByDefect = analysis.ByDefect.Select(e => new DefectParetoItemDto
            {
                DefectCode = e.DefectCode,
                DefectName = e.DefectName,
                Category = e.Category,
                Count = e.Count,
                Share = e.Share,
                CumulativeShare = e.CumulativeShare
            }).ToList(),
            ByCategory = analysis.ByCategory.Select(e => new DefectCategoryStatDto
            {
                Category = e.Category,
                Count = e.Count
            }).ToList(),
            KeyItemFails = analysis.KeyItemFails.Select(e => new KeyItemFailStatDto
            {
                InspectItemCode = e.InspectItemCode,
                ItemName = e.ItemName,
                FailOrders = e.FailOrders,
                FailItems = e.FailItems,
                Basis = e.Basis
            }).ToList()
        });
    }

    /// <summary>
    /// 解析并校验统计区间。两个统计端点共用，避免日期口径与区间上限各写一份后漂移。
    /// </summary>
    /// <param name="dateFrom">起始日期字符串，可空。</param>
    /// <param name="dateTo">截止日期字符串，可空。</param>
    /// <param name="from">解析出的起始日期。</param>
    /// <param name="to">解析出的截止日期。</param>
    /// <returns>校验失败时的错误体；通过返回 null。</returns>
    private static ApiError ResolveRange(String dateFrom, String dateTo, out DateTime from, out DateTime to)
    {
        var end = DateTime.Today;
        if (!dateTo.IsNullOrWhiteSpace() && !TryParseDate(dateTo, out end))
        {
            from = default;
            to = default;
            return new ApiError { Code = 400, Message = "dateTo 格式应为 yyyy-MM-dd" };
        }

        var start = end.AddDays(-(StatisticsService.DefaultDays - 1));
        if (!dateFrom.IsNullOrWhiteSpace() && !TryParseDate(dateFrom, out start))
        {
            from = default;
            to = default;
            return new ApiError { Code = 400, Message = "dateFrom 格式应为 yyyy-MM-dd" };
        }

        from = start;
        to = end;

        if (start > end) return new ApiError { Code = 400, Message = "dateFrom 不能晚于 dateTo" };

        // 一年的日粒度折线谁都看不清，也容易一次扫太多行，直接拦在前端可提示的范围内
        if ((end - start).TotalDays > MaxRangeDays)
            return new ApiError { Code = 400, Message = $"统计区间不能超过 {MaxRangeDays} 天" };

        return null;
    }

    /// <summary>按 yyyy-MM-dd 解析日期（不接受时区偏移写法，避免「日期漂一天」）。</summary>
    private static Boolean TryParseDate(String value, out DateTime date)
        => DateTime.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
