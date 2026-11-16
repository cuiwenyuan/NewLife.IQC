using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 报告生成请求（POST /api/report）。
/// </summary>
public class ReportRequestDto
{
    /// <summary>检验单 ID。</summary>
    public Int32 OrderID { get; set; }
}

/// <summary>
/// 检验报告（按检验单汇总，生成即返回，不持久化）。
/// </summary>
public class InspectionReportDto
{
    /// <summary>检验单 ID。</summary>
    public Int32 OrderID { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>物料编码。</summary>
    public String MaterialCode { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>状态。</summary>
    public String Status { get; set; }

    /// <summary>整批处置结论。</summary>
    public String Disposition { get; set; }

    /// <summary>处置批准人。</summary>
    public String DispositionApprover { get; set; }

    /// <summary>处置日期。</summary>
    public DateTime? DispositionDate { get; set; }

    /// <summary>创建时间。</summary>
    public DateTime CreateTime { get; set; }

    /// <summary>提交时间。</summary>
    public DateTime? SubmitTime { get; set; }

    /// <summary>检验项总数。</summary>
    public Int32 ItemCount { get; set; }

    /// <summary>不合格项数。</summary>
    public Int32 FailItemCount { get; set; }

    /// <summary>各检验项汇总。</summary>
    public List<ReportItemDto> Items { get; set; } = new List<ReportItemDto>();

    /// <summary>报告生成时间（ISO 8601）。</summary>
    public String GeneratedAt { get; set; }
}

/// <summary>
/// 报告单项汇总。
/// </summary>
public class ReportItemDto
{
    /// <summary>项目编码。</summary>
    public String ItemCode { get; set; }

    /// <summary>项目名称。</summary>
    public String ItemName { get; set; }

    /// <summary>检验类别。</summary>
    public String Category { get; set; }

    /// <summary>单项结论：Pass / Fail / NA / Pending。</summary>
    public String ItemResult { get; set; }

    /// <summary>是否关键项。</summary>
    public Boolean IsKeyItem { get; set; }

    /// <summary>是否禁止让步。</summary>
    public Boolean ForbidConcession { get; set; }

    /// <summary>实际抽检件数。</summary>
    public Int32 SampleCount { get; set; }

    /// <summary>不合格件数（逐件 PassFail=Fail）。</summary>
    public Int32 FailCount { get; set; }
}

/// <summary>
/// 报告发送请求（POST /api/report/send，FR-08）。
/// </summary>
public class ReportSendRequestDto
{
    /// <summary>检验单 ID。</summary>
    public Int32 OrderID { get; set; }

    /// <summary>接收人（可选，用于回执/通知）。</summary>
    public String Receiver { get; set; }

    /// <summary>发送渠道：Screen（默认，仅返回）/ Email / Print。当前仅 Screen 落地，其余预留。</summary>
    public String Channel { get; set; }
}

/// <summary>
/// 报告发送结果（不持久化；仅回执本次发送动作）。
/// </summary>
public class ReportSendResultDto
{
    /// <summary>检验单 ID。</summary>
    public Int32 OrderID { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>发送时间（ISO 8601）。</summary>
    public String SentAt { get; set; }

    /// <summary>接收人。</summary>
    public String Receiver { get; set; }

    /// <summary>渠道。</summary>
    public String Channel { get; set; }

    /// <summary>回执消息。</summary>
    public String Message { get; set; }

    /// <summary>本次发送的报告内容（与 GET /api/report/{id} 一致）。</summary>
    public InspectionReportDto Report { get; set; }
}

/// <summary>
/// 供应商可见报告（GET /api/report/supplier）。仅 PO Line 层级汇总，不含 Sequence、逐件明细与内部判定逻辑。
/// </summary>
public class SupplierReportDto
{
    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>PO Line 分组数量。</summary>
    public Int32 PoLineCount { get; set; }

    /// <summary>PO Line 分组列表。</summary>
    public List<SupplierPoLineReportDto> PoLines { get; set; } = new List<SupplierPoLineReportDto>();

    /// <summary>报告生成时间（ISO 8601）。</summary>
    public String GeneratedAt { get; set; }
}

/// <summary>
/// 供应商可见的单个 PO Line 报告分组。
/// </summary>
public class SupplierPoLineReportDto
{
    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>物料编码。</summary>
    public String MaterialCode { get; set; }

    /// <summary>该 PO Line 下的报告份数。</summary>
    public Int32 ReportCount { get; set; }

    /// <summary>最近一次处置结论。</summary>
    public String LatestDisposition { get; set; }

    /// <summary>最近报告时间。</summary>
    public DateTime? LatestReportDate { get; set; }

    /// <summary>逐份报告摘要（不暴露到货序次）。</summary>
    public List<SupplierReportSummaryDto> Reports { get; set; } = new List<SupplierReportSummaryDto>();
}

/// <summary>
/// 供应商可见的单份报告摘要。刻意不包含 SequenceNo、检验项、逐件记录、关键项与内部判定字段。
/// </summary>
public class SupplierReportSummaryDto
{
    /// <summary>检验单号（供应商可追溯的对外编号）。</summary>
    public String OrderNo { get; set; }

    /// <summary>整批处置结论。</summary>
    public String Disposition { get; set; }

    /// <summary>提交时间。</summary>
    public DateTime? SubmitTime { get; set; }
}
