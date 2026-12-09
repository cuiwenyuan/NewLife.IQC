using System;
using System.Collections.Generic;
using NewLife.IQC.Services.Dtos;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 报告生成请求（POST /api/report）。
/// </summary>
public class ReportRequestDto
{
    /// <summary>检验单 Id。</summary>
    public Int32 OrderId { get; set; }
}

/// <summary>
/// 报告批量导出请求（POST /api/report/export）。
/// </summary>
public class ReportBatchExportRequest
{
    /// <summary>检验单 Id 列表（去重后处理，单次上限由接口约束）。</summary>
    public List<Int32> OrderIds { get; set; } = new List<Int32>();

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
    /// <summary>检验单 Id。</summary>
    public Int32 OrderId { get; set; }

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
    /// <summary>检验单 Id。</summary>
    public Int32 OrderId { get; set; }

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
    public Int32 LogId { get; set; }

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

