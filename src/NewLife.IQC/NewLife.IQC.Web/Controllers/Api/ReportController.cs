using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;

using NewLife.Cube;
using NewLife.IQC.Web.Security;
using NewLife.Log;
using XCode.Membership;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 检验报告生成（Doc/04 §4.5，P2-3）。按检验单汇总项级与整批结论，返回结构化报告（不持久化）。
/// </summary>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/report")]
public class ReportController : ControllerBase
{
    /// <summary>
    /// 生成检验报告（POST /api/report，body: OrderID）。
    /// </summary>
    /// <param name="req">报告请求，OrderID 必须大于 0。</param>
    /// <returns>结构化检验报告；参数不合法返回 400，检验单不存在返回 404。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult<InspectionReportDto> Post([FromBody] ReportRequestDto req)
    {
        if (req == null || req.OrderID <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "OrderID 必须大于 0" });

        var order = InspectionOrder.FindByID(req.OrderID);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {req.OrderID} 不存在" });

        return Ok(BuildReport(order));
    }

    /// <summary>
    /// 获取检验报告（GET /api/report/{orderId}）。
    /// </summary>
    /// <param name="orderId">检验单 ID。</param>
    /// <returns>结构化检验报告；检验单不存在返回 404。</returns>
    [HttpGet("{orderId:int}")]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult<InspectionReportDto> Get(Int32 orderId)
    {
        var order = InspectionOrder.FindByID(orderId);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {orderId} 不存在" });

        return Ok(BuildReport(order));
    }

    /// <summary>
    /// 发送检验报告（POST /api/report/send，FR-08）。生成报告并回执本次发送动作；
    /// 当前 Screen 渠道仅返回报告（不持久化），Email/Print 预留扩展。
    /// </summary>
    /// <param name="req">发送请求，含 OrderID、渠道与接收人。</param>
    /// <returns>发送回执与报告快照；参数不合法返回 400，检验单不存在返回 404。</returns>
    [HttpPost("send")]
    [IqcPermission(IqcPermission.SendReport)]
    public ActionResult<ReportSendResultDto> Send([FromBody] ReportSendRequestDto req)
    {
        if (req == null || req.OrderID <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "OrderID 必须大于 0" });

        var order = InspectionOrder.FindByID(req.OrderID);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {req.OrderID} 不存在" });

        var report = BuildReport(order);
        var channel = String.IsNullOrWhiteSpace(req.Channel) ? "Screen" : req.Channel.Trim();
        return Ok(new ReportSendResultDto
        {
            OrderID = order.ID,
            OrderNo = order.OrderNo,
            SentAt = DateTime.Now.ToString("o"),
            Receiver = req.Receiver,
            Channel = channel,
            Message = "检验报告已发送（渠道 " + channel + "）" + (String.IsNullOrWhiteSpace(req.Receiver) ? "" : " 至 " + req.Receiver),
            Report = report
        });
    }

    /// <summary>
    /// 供应商报告（GET /api/report/supplier）。供应商按所属 Cube 部门名（SupplierCode）只见自身 PO Line 报告；
    /// 内部角色须显式提供 supplierCode 代查。响应不含 Sequence、逐件明细与内部判定逻辑。
    /// </summary>
    /// <returns>PO Line 层级报告；供应商未绑定部门返回 403。</returns>
    [HttpGet("supplier")]
    [IqcPermission(IqcPermission.ViewSupplierReport)]
    public ActionResult<SupplierReportDto> Supplier()
    {
        var user = ManagerProviderHelper.TryLogin(ManageProvider.Provider, HttpContext);
        var roles = IqcAccessPolicy.GetRoleNames(user);
        String supplierCode;

        if (IqcAccessPolicy.IsSupplier(roles))
        {
            supplierCode = IqcAccessPolicy.GetSupplierCode(user);
            if (String.IsNullOrWhiteSpace(supplierCode))
                return StatusCode(403, new ApiError { Code = 403, Message = "供应商账号未绑定部门（SupplierCode）" });
        }
        else
        {
            supplierCode = Request.Query["supplierCode"];
            if (String.IsNullOrWhiteSpace(supplierCode))
                return BadRequest(new ApiError { Code = 400, Message = "内部角色查询供应商报告须提供 supplierCode" });
        }

        // 内部角色代查是可追溯的敏感操作，写审计日志；供应商本人查询不记录（常规业务流量）。
        XTrace.WriteLine("供应商报告代查：用户={0}，supplierCode={1}", user?.Name, supplierCode);

        return Ok(BuildSupplierReport(supplierCode));
    }

    /// <summary>
    /// 汇总检验单为报告：项级结论 + 逐件不合格计数 + 整批处置。
    /// </summary>
    private static InspectionReportDto BuildReport(InspectionOrder order)
    {
        var items = InspectOrderItem.FindAllByOrderID(order.ID);
        var reportItems = new List<ReportItemDto>();
        foreach (var it in items)
        {
            var recs = InspectRecord.FindAllByItemID(it.ID);
            var fail = recs.Count(r => r.PassFail == InspectionJudger.Fail);
            reportItems.Add(new ReportItemDto
            {
                ItemCode = it.ItemCode,
                ItemName = it.ItemName,
                Category = it.Category,
                ItemResult = it.ItemResult,
                IsKeyItem = it.IsKeyItem,
                ForbidConcession = it.ForbidConcession,
                SampleCount = it.SampleCount,
                FailCount = fail
            });
        }

        return new InspectionReportDto
        {
            OrderID = order.ID,
            OrderNo = order.OrderNo,
            MaterialCode = order.MaterialCode,
            SupplierCode = order.SupplierCode,
            Status = order.Status,
            Disposition = order.Disposition,
            DispositionApprover = order.DispositionApprover,
            DispositionDate = order.DispositionDate == default ? null : order.DispositionDate,
            CreateTime = order.CreateTime,
            SubmitTime = order.SubmitTime == default ? null : order.SubmitTime,
            ItemCount = items.Count,
            FailItemCount = items.Count(i => i.ItemResult == InspectionJudger.Fail),
            Items = reportItems,
            GeneratedAt = DateTime.Now.ToString("o")
        };
    }

    /// <summary>
    /// 构造供应商 PO Line 层级报告（纯函数，便于单测直接验证隔离边界）。
    /// </summary>
    /// <param name="supplierCode">供应商编码，精确匹配，不接受模糊。</param>
    /// <returns>按 PO + 行号 + 物料分组的报告；无数据时空列表。</returns>
    /// <remarks>刻意不返回 SequenceNo、检验项、逐件记录、关键项与内部判定字段，防止供应商反推内部质量逻辑。</remarks>
    public static SupplierReportDto BuildSupplierReport(String supplierCode)
    {
        var orders = InspectionOrder.FindAllBySupplierCode(supplierCode);
        var lines = new List<SupplierPoLineReportDto>();

        foreach (var group in orders.GroupBy(o => new { o.PONumber, o.POLineNo, o.MaterialCode }))
        {
            var list = group.OrderByDescending(o => o.CreateTime).ToList();
            var latest = list[0];
            lines.Add(new SupplierPoLineReportDto
            {
                PONumber = group.Key.PONumber,
                POLineNo = group.Key.POLineNo,
                MaterialCode = group.Key.MaterialCode,
                ReportCount = list.Count,
                LatestDisposition = latest.Disposition,
                LatestReportDate = latest.SubmitTime == default ? latest.CreateTime : latest.SubmitTime,
                Reports = list.Select(o => new SupplierReportSummaryDto
                {
                    OrderNo = o.OrderNo,
                    Disposition = o.Disposition,
                    SubmitTime = o.SubmitTime == default ? null : o.SubmitTime
                }).ToList()
            });
        }

        return new SupplierReportDto
        {
            SupplierCode = supplierCode,
            PoLineCount = lines.Count,
            PoLines = lines,
            GeneratedAt = DateTime.Now.ToString("o")
        };
    }
}
