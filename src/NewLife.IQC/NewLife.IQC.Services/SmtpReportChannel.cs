using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;

namespace NewLife.IQC.Services;

/// <summary>
/// 邮件发送配置。对应 appsettings 节点 <c>Iqc:Smtp</c>。
/// </summary>
/// <remarks>
/// 与 <c>Iqc:ExternalApi</c> / <c>Iqc:ReceiptSync</c> 同一套配置约定：所有外部对接参数集中在 <c>Iqc</c> 段，
/// 生产环境密码走环境变量 <c>Iqc__Smtp__Password</c>，不落 appsettings 文件。
/// <para>
/// <see cref="Enabled"/> 默认 false —— 没给参数时点「发送」仍是原来的 Screen 回执行为，不会突然对外发信。
/// </para>
/// </remarks>
public class SmtpOptions
{
    /// <summary>appsettings 配置节点名。</summary>
    public const String SectionName = "Iqc:Smtp";

    /// <summary>是否启用邮件渠道。默认 false。</summary>
    public Boolean Enabled { get; set; }

    /// <summary>SMTP 主机，如 <c>smtp.exmail.qq.com</c>。</summary>
    public String Host { get; set; }

    /// <summary>SMTP 端口。默认 25；SSL 465 时须同步改 <see cref="UseSsl"/>。</summary>
    public Int32 Port { get; set; } = 25;

    /// <summary>是否启用 SSL/TLS（465 端口通常为 true，587 用 STARTTLS 视服务器而定）。</summary>
    public Boolean UseSsl { get; set; }

    /// <summary>登录账号；留空表示匿名发送（用本机默认凭据）。</summary>
    public String UserName { get; set; }

    /// <summary>登录密码。生产建议用环境变量 <c>Iqc__Smtp__Password</c> 覆盖。</summary>
    public String Password { get; set; }

    /// <summary>发件邮箱，必填。</summary>
    public String From { get; set; }

    /// <summary>发件人显示名。默认 NewLife.IQC。</summary>
    public String FromDisplayName { get; set; } = "NewLife.IQC";

    /// <summary>发送超时（秒）。默认 30。</summary>
    public Int32 TimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// 邮件渠道：把报告 PDF 作为附件投递给解析出的收件人。
/// </summary>
/// <remarks>
/// <para>
/// 渠道实现只负责「投递动作」，收件人解析、二次确认与 SendLog 留痕都在 <see cref="ReportSendService"/>，
/// 因此换渠道不动业务编排。
/// </para>
/// <para>
/// 可预期的失败（未启用、配置缺失、SMTP 拒绝）一律返回 <c>Success=false</c> 而不是抛异常——
/// 让调用方拿到明确的失败说明并照常落 SendLog；只有真正无法继续的程序异常才允许向上抛。
/// </para>
/// </remarks>
public class SmtpReportChannel : IReportChannel
{
    /// <summary>渠道名（与前端 DTO 注释里的 <c>Email</c> 保持一致）。</summary>
    public const String ChannelName = "Email";

    private readonly SmtpOptions _options;

    /// <summary>渠道名。</summary>
    public String Name => ChannelName;

    /// <summary>邮件渠道必须带 PDF 附件。</summary>
    public Boolean RequiresAttachment => true;

    /// <summary>
    /// 实际投递动作的替换点：默认走 <see cref="System.Net.Mail.SmtpClient"/>，
    /// 单测替换成假的即可验证邮件构造与失败分支，不需要真 SMTP 服务器。
    /// </summary>
    public Action<MailMessage> Sender { get; set; }

    /// <summary>构造邮件渠道。</summary>
    /// <param name="options">SMTP 配置；null 时按未启用处理。</param>
    public SmtpReportChannel(SmtpOptions options)
    {
        _options = options ?? new SmtpOptions();
        Sender = SendViaSmtp;
    }

    /// <summary>投递报告邮件。</summary>
    /// <param name="context">投递上下文。</param>
    /// <returns>投递结果；失败时 <c>Success=false</c> 且带原因。</returns>
    public ReportDeliveryResult Dispatch(ReportDeliveryContext context)
    {
        if (context == null) return Fail("投递上下文为空");
        if (!_options.Enabled) return Fail("邮件渠道未启用（Iqc:Smtp:Enabled=false）");
        if (_options.Host.IsNullOrWhiteSpace()) return Fail("未配置 SMTP 主机（Iqc:Smtp:Host）");
        if (_options.From.IsNullOrWhiteSpace()) return Fail("未配置发件邮箱（Iqc:Smtp:From）");

        var emails = context.Emails?.Where(e => !e.IsNullOrWhiteSpace())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
        if (emails.Count == 0) return Fail("没有可投递的邮箱（请维护供应商主联系人，或显式指定收件人）");
        if (context.Attachment == null || context.Attachment.Length == 0) return Fail("报告附件为空，无法发送邮件");

        using var mail = new MailMessage
        {
            Subject = context.Subject ?? String.Empty,
            Body = context.Body ?? String.Empty,
            IsBodyHtml = false,
        };
        mail.From = new MailAddress(_options.From, _options.FromDisplayName.IsNullOrWhiteSpace() ? null : _options.FromDisplayName);
        foreach (var email in emails) mail.To.Add(email);
        mail.Attachments.Add(new Attachment(
            new MemoryStream(context.Attachment),
            context.AttachmentName.IsNullOrWhiteSpace() ? "report.pdf" : context.AttachmentName,
            "application/pdf"));

        try
        {
            Sender(mail);
        }
        catch (Exception ex)
        {
            // SMTP 服务器拒绝、网络不通、认证失败都属可预期失败，吞掉交给服务层记 Fail 日志
            return Fail($"SMTP 投递失败：{ex.Message}");
        }

        return new ReportDeliveryResult
        {
            Success = true,
            Message = $"邮件已投递至 {String.Join(";", emails)}",
        };
    }

    private static ReportDeliveryResult Fail(String message) => new() { Success = false, Message = message };

    /// <summary>真实的 SMTP 投递。</summary>
    private void SendViaSmtp(MailMessage mail)
    {
        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.UseSsl,
            Timeout = Math.Max(1, _options.TimeoutSeconds) * 1000,
            UseDefaultCredentials = _options.UserName.IsNullOrWhiteSpace(),
        };
        if (!_options.UserName.IsNullOrWhiteSpace())
            client.Credentials = new NetworkCredential(_options.UserName, _options.Password);

        client.Send(mail);
    }
}
