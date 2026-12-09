using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Reporting;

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
    /// <summary>批量导出单次上限（内存内生成 + 打包，必须限量）。</summary>
    private const Int32 MaxBatchExportCount = 50;

    /// <summary>
    /// 导出单份检验报告文件（GET /api/report/{orderId}/export，FR-08-02）。
    /// </summary>
    /// <param name="orderId">检验单 Id。</param>
    /// <param name="format">导出格式：xlsx（默认）/ pdf。</param>
    /// <param name="lang">输出语言：zh-CN（默认）/ en-US。</param>
    /// <returns>文件流；格式非法返回 400，检验单不存在返回 404。</returns>
    /// <remarks>
    /// 与 <c>GET /api/report/{orderId}</c> 同源同权限：结构化报告与文件导出共用 BuildReport，
    /// 避免"屏幕看到的"和"导出的"出现两套口径。
    /// </remarks>
    [HttpGet("{orderId:int}/export")]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult Export(Int32 orderId, [FromQuery] String format, [FromQuery] String lang)
    {
        var kind = ReportFormatKind.Parse(format);
        if (kind == null)
            return BadRequest(new ApiError { Code = 400, Message = "format 仅支持 xlsx 或 pdf" });

        var order = InspectionOrder.FindById(orderId);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {orderId} 不存在" });

        var language = ReportText.Parse(lang);
        var report = BuildReport(order);
        var file = Render(report, kind, language);

        return File(file, ReportFormatKind.ContentType(kind), BuildFileName(report, kind));
    }

    /// <summary>
    /// 批量导出检验报告（POST /api/report/export），返回 zip 包（FR-08-02）。
    /// </summary>
    /// <param name="req">批量导出请求：检验单 Id 列表 + 格式 + 语言。</param>
    /// <returns>zip 文件流；参数非法返回 400。</returns>
    /// <remarks>
    /// 单次上限 50 份：报告在内存中生成并打包，不落临时文件，必须给上限防止大请求把工作进程内存打满。
    /// 不存在的单号会被跳过并在文件名上体现——批量导出不应因一条脏 Id 整体失败。
    /// </remarks>
    [HttpPost("export")]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult ExportBatch([FromBody] ReportBatchExportRequest req)
    {
        if (req?.OrderIds == null || req.OrderIds.Count == 0)
            return BadRequest(new ApiError { Code = 400, Message = "OrderIds 不能为空" });

        var kind = ReportFormatKind.Parse(req.Format);
        if (kind == null)
            return BadRequest(new ApiError { Code = 400, Message = "format 仅支持 xlsx 或 pdf" });

        var ids = req.OrderIds.Where(i => i > 0).Distinct().ToList();
        if (ids.Count == 0)
            return BadRequest(new ApiError { Code = 400, Message = "OrderIds 无有效值" });
        if (ids.Count > MaxBatchExportCount)
            return BadRequest(new ApiError { Code = 400, Message = $"单次批量导出不超过 {MaxBatchExportCount} 份，请分批处理" });

        var language = ReportText.Parse(req.Language);
        var files = new List<(String Name, Byte[] Content)>();
        var missing = new List<Int32>();

        foreach (var id in ids)
        {
            var order = InspectionOrder.FindById(id);
            if (order == null)
            {
                missing.Add(id);
                continue;
            }

            var report = BuildReport(order);
            files.Add((BuildFileName(report, kind), Render(report, kind, language)));
        }

        if (files.Count == 0)
            return NotFound(new ApiError { Code = 404, Message = $"检验单均不存在：{String.Join(",", missing)}" });

        var zip = ReportPackage.Zip(files);
        var name = $"IQC-Reports-{DateTime.Now:yyyyMMddHHmmss}.zip";

        return File(zip, ReportFormatKind.ContentType(ReportFormatKind.Zip), name);
    }

    /// <summary>
    /// 取当前操作人姓名。取不到（无 HttpContext、或认证组件未初始化）时返回 null。
    /// </summary>
    /// <returns>操作人姓名或 null。</returns>
    /// <remarks>
    /// 操作人只是留痕信息，不应成为发送的前置条件：Cube 的登录态解析在单元测试等
    /// 无请求上下文的场景会失败，这里显式降级而不是让整次发送抛异常。
    /// </remarks>
    // 沿用登录名（不是显示名）：SendLog 既有数据与单测均以登录名为准，改显示名会让历史记录口径不一致。
    private String CurrentUserName() => CurrentUserAccessor.Get(HttpContext)?.Name;

    /// <summary>渲染报告文件（格式分支集中在此，便于日后新增格式）。</summary>
    private static Byte[] Render(InspectionReportDto report, String kind, ReportLanguage language)
        => kind == ReportFormatKind.Pdf
            ? ReportPdfExporter.Build(report, language)
            : ReportExcelExporter.Build(report, language);

    /// <summary>构造下载文件名：单号 + 扩展名，去掉路径非法字符。</summary>
    private static String BuildFileName(InspectionReportDto report, String kind)
    {
        var orderNo = String.IsNullOrWhiteSpace(report.OrderNo) ? "report" : report.OrderNo;
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new String(orderNo.Where(c => !invalid.Contains(c)).ToArray());

        return $"{safe}.{kind}";
    }

    /// <summary>
    /// 生成检验报告（POST /api/report，body: OrderId）。
    /// </summary>
    /// <param name="req">报告请求，OrderId 必须大于 0。</param>
    /// <returns>结构化检验报告；参数不合法返回 400，检验单不存在返回 404。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult<InspectionReportDto> Post([FromBody] ReportRequestDto req)
    {
        if (req == null || req.OrderId <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "OrderId 必须大于 0" });

        var order = InspectionOrder.FindById(req.OrderId);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {req.OrderId} 不存在" });

        return Ok(BuildReport(order));
    }

    /// <summary>
    /// 获取检验报告（GET /api/report/{orderId}）。
    /// </summary>
    /// <param name="orderId">检验单 Id。</param>
    /// <returns>结构化检验报告；检验单不存在返回 404。</returns>
    [HttpGet("{orderId:int}")]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult<InspectionReportDto> Get(Int32 orderId)
    {
        var order = InspectionOrder.FindById(orderId);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {orderId} 不存在" });

        return Ok(BuildReport(order));
    }

    /// <summary>
    /// 发送检验报告（POST /api/report/send，FR-08）。两段式：未确认只返回收件人预览；
    /// 确认后经渠道投递并落 <see cref="SendLog"/>（成功与失败都留痕）。
    /// </summary>
    /// <param name="req">发送请求，含 OrderId、渠道、收件人与二次确认标记。</param>
    /// <param name="service">发送服务（由 DI 注入；单元测试可省略，省略时按无渠道处理）。</param>
    /// <returns>
    /// 发送回执与报告快照；参数不合法 / 渠道不支持 / 收件人无法解析返回 400，检验单不存在返回 404。
    /// </returns>
    /// <remarks>
    /// 收件人默认取供应商主联系人（<c>SupplierContact</c>），可由 <c>Receiver</c> 覆盖。
    /// 渠道由 DI 注入（Screen 恒可用；<c>Email</c> 由 <c>Iqc:Smtp</c> 配置启用）；企微 / 钉钉按 <see cref="IReportChannel"/> 新增实现即可接入。
    /// 参数保持可选是为了让不依赖 DI 的单元测试仍能 <c>new ReportController().Send(req)</c>。
    /// </remarks>
    [HttpPost("send")]
    [IqcPermission(IqcPermission.SendReport)]
    public ActionResult<ReportSendResultDto> Send([FromBody] ReportSendRequestDto req,
        [FromServices] ReportSendService service = null)
    {
        if (req == null || req.OrderId <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "OrderId 必须大于 0" });

        var order = InspectionOrder.FindById(req.OrderId);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {req.OrderId} 不存在" });

        var report = BuildReport(order);
        var language = ReportText.Parse(req.Language);
        var mail = ReportMailComposer.Compose(report, language);

        var command = new ReportSendCommand
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            SupplierCode = report.SupplierCode,
            Channel = req.Channel,
            Receiver = req.Receiver,
            Confirmed = req.Confirmed,
            Subject = mail.Subject,
            Body = mail.Body,
            Sender = CurrentUserName(),
            // 附件延迟渲染：只有需要附件的渠道才会真正生成 PDF
            AttachmentFactory = () => Render(report, ReportFormatKind.Pdf, language),
        };

        ReportSendOutcome outcome;
        try
        {
            outcome = (service ?? new ReportSendService()).Send(command);
        }
        catch (IqcBusinessException ex)
        {
            return BadRequest(new ApiError { Code = 400, Message = ex.Message });
        }

        // 已确认却发不出去（收件人缺失）必须明确报错，不能静默成功
        if (req.Confirmed && !outcome.CanSend)
            return BadRequest(new ApiError { Code = 400, Message = outcome.Message });

        return Ok(new ReportSendResultDto
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            SentAt = (outcome.Log?.SendTime ?? DateTime.Now).ToString("o"),
            Receiver = outcome.Recipients.Count == 0 ? null : String.Join(";", outcome.Recipients.Select(e => e.Name)),
            Channel = outcome.Channel,
            Subject = outcome.Subject,
            Message = outcome.Message,
            NeedsConfirm = outcome.NeedsConfirm,
            CanSend = outcome.CanSend,
            Success = outcome.Success,
            LogId = outcome.Log?.Id ?? 0,
            Status = outcome.Log?.Status,
            Recipients = outcome.Recipients
                .Select(e => new ReportRecipientDto { Name = e.Name, Email = e.Email, IsPrimary = e.IsPrimary })
                .ToList(),
            Report = report,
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
        var user = CurrentUserAccessor.Get(HttpContext);
        var roles = user?.Roles ?? [];
        String supplierCode;

        if (IqcAccessPolicy.IsSupplier(roles))
        {
            supplierCode = user.SupplierCode;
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
        var items = InspectOrderItem.Finder.FindAllByOrderId(order.Id);
        var reportItems = new List<ReportItemDto>();
        foreach (var it in items)
        {
            var recs = InspectRecord.FindAllByItemId(it.Id);
            var fail = recs.Count(r => r.PassFail == InspectionJudger.Fail);
            reportItems.Add(new ReportItemDto
            {
                InspectItemCode = it.InspectItemCode,
                ItemName = it.ItemName,
                Category = it.Category,
                StdValue = it.StdValue,
                LowerLimit = it.LowerLimit,
                UpperLimit = it.UpperLimit,
                Unit = it.Unit,
                DecimalPlaces = it.DecimalPlaces,
                IncludeUpper = it.IncludeUpper,
                IncludeLower = it.IncludeLower,
                ReferenceValue = it.ReferenceValue,
                Equipment = it.Equipment,
                Ac = it.Ac,
                ItemResult = it.ItemResult,
                IsKeyItem = it.IsKeyItem,
                Basis = it.Basis,
                ForbidConcession = it.ForbidConcession,
                SampleCount = it.SampleCount,
                FailCount = fail
            });
        }

        return new InspectionReportDto
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            RCNumber = order.RCNumber,
            RCLineNo = order.RCLineNo,
            PONumber = order.PONumber,
            POLineNo = order.POLineNo,
            SequenceNo = order.SequenceNo,
            InspectCount = order.InspectCount,
            OriginalOrderNo = order.OriginalOrderNo,
            PlanVersion = order.PlanVersion,
            ItemCode = order.ItemCode,
            // 物料/供应商标名走生成实体的精确查询（带缓存），缺失时留空而不是抛错——报告不该因主数据缺失而不可出。
            ItemName = Entities.ItemMaster.FindByItemCode(order.ItemCode)?.ItemName,
            SupplierCode = order.SupplierCode,
            // 全限定：本类有同名动作方法 Supplier()，直接用 Supplier 会被解析成方法组
            SupplierName = NewLife.IQC.Entities.Supplier.FindBySupplierCode(order.SupplierCode)?.Name,
            SampleMode = order.SampleMode,
            SampleCountVisual = order.SampleCountVisual,
            SampleCountDimension = order.SampleCountDimension,
            SampleCountFunction = order.SampleCountFunction,
            CreateUserName = order.CreateUserName,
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
        var orders = InspectionOrder.Finder.FindAllBySupplierCode(supplierCode);
        var lines = new List<SupplierPoLineReportDto>();

        foreach (var group in orders.GroupBy(o => new { o.PONumber, o.POLineNo, o.ItemCode }))
        {
            var list = group.OrderByDescending(o => o.CreateTime).ToList();
            var latest = list[0];
            lines.Add(new SupplierPoLineReportDto
            {
                PONumber = group.Key.PONumber,
                POLineNo = group.Key.POLineNo,
                ItemCode = group.Key.ItemCode,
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
