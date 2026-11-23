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

    /// <summary>收货单号（RC Number）。</summary>
    public String RCNumber { get; set; }

    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次。</summary>
    public Int32 SequenceNo { get; set; }

    /// <summary>检验次数（1=初检，2+=复检）。</summary>
    public Int32 InspectCount { get; set; }

    /// <summary>原检验单号（复检单指向原单，非复检为 null）。</summary>
    public String OriginalOrderNo { get; set; }

    /// <summary>检验方案版本号（标准快照来源版本）。</summary>
    public Int32 PlanVersion { get; set; }

    /// <summary>物料编码。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称。</summary>
    public String ItemName { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>供应商名称。</summary>
    public String SupplierName { get; set; }

    /// <summary>抽样模式：Category / Unified。</summary>
    public String SampleMode { get; set; }

    /// <summary>外观类抽检件数。</summary>
    public Int32 SampleCountVisual { get; set; }

    /// <summary>尺寸类抽检件数。</summary>
    public Int32 SampleCountDimension { get; set; }

    /// <summary>性能类抽检件数。</summary>
    public Int32 SampleCountFunction { get; set; }

    /// <summary>检验员（检验单创建人）。</summary>
    public String CreateUserName { get; set; }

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
    public String InspectItemCode { get; set; }

    /// <summary>项目名称。</summary>
    public String ItemName { get; set; }

    /// <summary>检验类别。</summary>
    public String Category { get; set; }

    /// <summary>标准值（快照，0 表示未配置，此时看参考值/公差）。</summary>
    public Decimal StdValue { get; set; }

    /// <summary>下限（数值型）。</summary>
    public Decimal LowerLimit { get; set; }

    /// <summary>上限（数值型）。</summary>
    public Decimal UpperLimit { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>小数位数。</summary>
    public Int32 DecimalPlaces { get; set; }

    /// <summary>是否包含上限（含 = ≥/≤）。</summary>
    public Boolean IncludeUpper { get; set; }

    /// <summary>是否包含下限。</summary>
    public Boolean IncludeLower { get; set; }

    /// <summary>参考值（性能型描述）。</summary>
    public String ReferenceValue { get; set; }

    /// <summary>检具。</summary>
    public String Equipment { get; set; }

    /// <summary>合格判定数 Ac。</summary>
    public Int32 Ac { get; set; }

    /// <summary>单项结论：Pass / Fail / NA / Pending。</summary>
    public String ItemResult { get; set; }

    /// <summary>是否关键项。</summary>
    public Boolean IsKeyItem { get; set; }

    /// <summary>关键项依据（图纸号 / 规范条款 / 客诉单）；非关键项通常为空。</summary>
    public String Basis { get; set; }

    /// <summary>是否禁止让步。</summary>
    public Boolean ForbidConcession { get; set; }

    /// <summary>实际抽检件数。</summary>
    public Int32 SampleCount { get; set; }

    /// <summary>不合格件数（逐件 PassFail=Fail）。</summary>
    public Int32 FailCount { get; set; }
}

/// <summary>
/// 报告批量导出请求（POST /api/report/export）。
/// </summary>
public class ReportBatchExportRequest
{
    /// <summary>检验单 ID 列表（去重后处理，单次上限由接口约束）。</summary>
    public List<Int32> OrderIDs { get; set; } = new List<Int32>();

    /// <summary>格式：xlsx（默认）/ pdf。</summary>
    public String Format { get; set; }

    /// <summary>语言：zh-CN（默认）/ en-US。</summary>
    public String Language { get; set; }
}

/// <summary>
/// 报告发送请求（POST /api/report/send，FR-08）。
/// </summary>
/// <remarks>
/// 两段式：<see cref="Confirmed"/> 为 false（默认）时只做预检并返回收件人预览，不投递、不写日志；
/// 前端展示预览并让用户确认后，再带 <see cref="Confirmed"/>=true 调用一次完成发送。
/// </remarks>
public class ReportSendRequestDto
{
    /// <summary>检验单 ID。</summary>
    public Int32 OrderID { get; set; }

    /// <summary>显式收件人（可选）。留空则自动取供应商主联系人；多个以分号/逗号分隔，含 @ 视为邮箱。</summary>
    public String Receiver { get; set; }

    /// <summary>发送渠道：Screen（默认，屏幕回执）/ Email / Print。当前仅 Screen 落地，其余需注册实现。</summary>
    public String Channel { get; set; }

    /// <summary>是否已通过发送前二次确认。为 false 时只返回预检结果。</summary>
    public Boolean Confirmed { get; set; }

    /// <summary>主题与正文语言：zh-CN（默认）/ en-US。</summary>
    public String Language { get; set; }
}

/// <summary>
/// 报告发送结果（回执本次发送动作；确认发送后已落 SendLog）。
/// </summary>
public class ReportSendResultDto
{
    /// <summary>检验单 ID。</summary>
    public Int32 OrderID { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>发送时间（ISO 8601）。</summary>
    public String SentAt { get; set; }

    /// <summary>接收人（多个以分号分隔）。</summary>
    public String Receiver { get; set; }

    /// <summary>渠道。</summary>
    public String Channel { get; set; }

    /// <summary>主题（预览时展示，便于确认发的是什么）。</summary>
    public String Subject { get; set; }

    /// <summary>回执消息。</summary>
    public String Message { get; set; }

    /// <summary>是否需要二次确认（true 表示本次只预检，未投递）。</summary>
    public Boolean NeedsConfirm { get; set; }

    /// <summary>是否具备发送条件（收件人可解析）。为 false 时前端应提示先维护联系人。</summary>
    public Boolean CanSend { get; set; }

    /// <summary>是否发送成功（仅已确认的调用有意义）。</summary>
    public Boolean Success { get; set; }

    /// <summary>解析出的收件人列表（预览用）。</summary>
    public List<ReportRecipientDto> Recipients { get; set; } = new List<ReportRecipientDto>();

    /// <summary>发送日志编号（未投递为 0）。</summary>
    public Int32 LogID { get; set; }

    /// <summary>发送日志状态：Success / Fail（未投递为 null）。</summary>
    public String Status { get; set; }

    /// <summary>本次发送的报告内容（与 GET /api/report/{id} 一致）。</summary>
    public InspectionReportDto Report { get; set; }
}

/// <summary>
/// 报告收件人（预览用）。
/// </summary>
public class ReportRecipientDto
{
    /// <summary>联系人姓名。</summary>
    public String Name { get; set; }

    /// <summary>邮箱（可能为空：显式指定了姓名但通讯录中没有该人）。</summary>
    public String Email { get; set; }

    /// <summary>是否主联系人。</summary>
    public Boolean IsPrimary { get; set; }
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
    public String ItemCode { get; set; }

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
