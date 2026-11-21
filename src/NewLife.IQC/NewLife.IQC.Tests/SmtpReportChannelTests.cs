using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Text;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>邮件报告渠道（A2）：配置校验、邮件构造、失败吞掉与渠道注册。</summary>
public class SmtpReportChannelTests
{
    private static SmtpOptions EnabledOptions() => new()
    {
        Enabled = true,
        Host = "smtp.example.com",
        Port = 25,
        UserName = "iqc@example.com",
        Password = "secret",
        From = "iqc@example.com",
        FromDisplayName = "IQC 质检",
        TimeoutSeconds = 10,
    };

    private static ReportDeliveryContext Context() => new()
    {
        OrderID = 1,
        OrderNo = "IQC-20261121-001",
        Subject = "检验报告 IQC-20261121-001",
        Body = "整批结论：拒收，请查收附件。",
        Emails = ["buyer@example.com", "BUYER@example.com", " "],
        AttachmentName = "IQC-20261121-001.pdf",
        Attachment = Encoding.ASCII.GetBytes("%PDF-1.4 test"),
    };

    [Fact(DisplayName = "邮件渠道：渠道名 Email，且必须渲染 PDF 附件")]
    public void Channel_Meta_RequiresAttachment()
    {
        var channel = new SmtpReportChannel(EnabledOptions());

        Assert.Equal("Email", channel.Name);
        Assert.True(channel.RequiresAttachment);
    }

    [Fact(DisplayName = "邮件渠道：未启用时明确失败且不调用投递")]
    public void Dispatch_Disabled_ReturnsFailure()
    {
        var invoked = false;
        var channel = new SmtpReportChannel(new SmtpOptions { Host = "smtp.example.com", From = "iqc@example.com" })
        {
            Sender = _ => invoked = true,
        };

        var result = channel.Dispatch(Context());

        Assert.False(result.Success);
        Assert.Contains("未启用", result.Message);
        Assert.False(invoked);
    }

    [Fact(DisplayName = "邮件渠道：缺主机/发件人/收件人/附件逐个拦截")]
    public void Dispatch_MissingInputs_ReturnsFailure()
    {
        var options = EnabledOptions();
        var context = Context();

        options.Host = " ";
        Assert.Contains("SMTP 主机", new SmtpReportChannel(options).Dispatch(context).Message);

        options.Host = "smtp.example.com";
        options.From = " ";
        Assert.Contains("发件邮箱", new SmtpReportChannel(options).Dispatch(context).Message);

        var noRecipient = Context();
        noRecipient.Emails = [];
        Assert.Contains("没有可投递的邮箱", new SmtpReportChannel(EnabledOptions()).Dispatch(noRecipient).Message);

        var noAttachment = Context();
        noAttachment.Attachment = null;
        Assert.Contains("附件为空", new SmtpReportChannel(EnabledOptions()).Dispatch(noAttachment).Message);
    }

    [Fact(DisplayName = "邮件渠道：构造带 PDF 附件的邮件并去重收件人")]
    public void Dispatch_Success_BuildsMailWithAttachment()
    {
        String from = null, subject = null, body = null, attachmentName = null;
        var to = new List<String>();
        var attachmentSize = 0;

        var channel = new SmtpReportChannel(EnabledOptions())
        {
            Sender = mail =>
            {
                // MailMessage 在 Dispatch 结束后即 Dispose，断言所需的值必须在委托里先取出来
                from = mail.From.Address;
                subject = mail.Subject;
                body = mail.Body;
                to.AddRange(mail.To.Select(e => e.Address));
                attachmentName = mail.Attachments[0].Name;
                attachmentSize = mail.Attachments[0].ContentStream.ReadByte();
            },
        };

        var result = channel.Dispatch(Context());

        Assert.True(result.Success, result.Message);
        Assert.Contains("邮件已投递至", result.Message);
        Assert.Equal("iqc@example.com", from);
        Assert.Equal("检验报告 IQC-20261121-001", subject);
        Assert.Contains("拒收", body);
        Assert.Equal(new[] { "buyer@example.com" }, to);    // 大小写不同视为同一收件人，空串已剔除
        Assert.Equal("IQC-20261121-001.pdf", attachmentName);
        Assert.Equal('%', (Char)attachmentSize);            // PDF 原文进了附件流
    }

    [Fact(DisplayName = "邮件渠道：SMTP 异常吞成失败结果，不中断发送编排")]
    public void Dispatch_SmtpException_ReturnsFailure()
    {
        var channel = new SmtpReportChannel(EnabledOptions())
        {
            Sender = _ => throw new SmtpException("服务器拒绝投递"),
        };

        var result = channel.Dispatch(Context());

        Assert.False(result.Success);
        Assert.Contains("SMTP 投递失败", result.Message);
        Assert.Contains("服务器拒绝投递", result.Message);
    }

    [Fact(DisplayName = "渠道注册：Screen 默认不需要附件，Email 需要且大小写不敏感")]
    public void Service_RegistersEmailChannel()
    {
        var service = new ReportSendService(new IReportChannel[]
        {
            new ScreenReportChannel(),
            new SmtpReportChannel(EnabledOptions()),
        });

        Assert.Equal(2, service.ChannelNames.Count);
        Assert.Contains(service.ChannelNames, e => e == "Screen");
        Assert.Contains(service.ChannelNames, e => e == "Email");
        Assert.False(service.RequiresAttachment("Screen"));
        Assert.True(service.RequiresAttachment("email"));
        Assert.Throws<IqcBusinessException>(() => service.RequiresAttachment("dingtalk"));
    }
}
