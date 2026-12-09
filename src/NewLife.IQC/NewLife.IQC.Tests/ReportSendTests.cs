using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Reporting;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>报告发送测试（B3，FR-08）：收件人解析、二次确认、SendLog 留痕、渠道失败处理、端点契约。</summary>
public class ReportSendTests
{
    #region 测试替身
    /// <summary>可编程渠道：用于验证投递失败、异常、附件按需渲染等分支。</summary>
    private sealed class FakeChannel : IReportChannel
    {
        private readonly ReportDeliveryResult _result;
        private readonly Exception _error;

        public FakeChannel(String name, ReportDeliveryResult result = null, Exception error = null, Boolean requiresAttachment = false)
        {
            Name = name;
            _result = result;
            _error = error;
            RequiresAttachment = requiresAttachment;
        }

        public String Name { get; }
        public Boolean RequiresAttachment { get; }
        public Boolean Dispatched { get; private set; }
        public ReportDeliveryContext LastContext { get; private set; }

        public ReportDeliveryResult Dispatch(ReportDeliveryContext context)
        {
            Dispatched = true;
            LastContext = context;
            if (_error != null) throw _error;

            return _result ?? new ReportDeliveryResult { Success = true, Message = "ok" };
        }
    }

    private static ReportSendService NewService(params IReportChannel[] channels)
        => channels.Length == 0 ? new ReportSendService() : new ReportSendService(channels);

    private static void SeedContact(String supplierCode, String name, String email, Boolean primary = false)
        => new SupplierContact { SupplierCode = supplierCode, ContactName = name, Email = email, IsPrimary = primary }.Insert();

    private static ReportSendCommand NewCommand(String channel = null, String receiver = null, Boolean confirmed = false) => new()
    {
        OrderId = 1,
        OrderNo = "IQC-SEND-1",
        SupplierCode = "SUP1",
        Channel = channel,
        Receiver = receiver,
        Confirmed = confirmed,
        Subject = "[IQC] 进货检验报告 IQC-SEND-1 M001",
        Body = "正文",
        Sender = "tester",
    };
    #endregion

    #region 收件人解析
    [Fact(DisplayName = "收件人：未指定时取供应商主联系人")]
    public void Resolve_Defaults_ToPrimaryContact()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "张三", "zhangsan@a.com", false);
        SeedContact("SUP1", "李四", "lisi@a.com", true);

        var list = NewService().ResolveRecipients("SUP1", null);

        var one = Assert.Single(list);
        Assert.Equal("李四", one.Name);
        Assert.Equal("lisi@a.com", one.Email);
        Assert.True(one.IsPrimary);
    }

    [Fact(DisplayName = "收件人：无主联系人时只取最早一条有邮箱的，不群发")]
    public void Resolve_NoPrimary_TakesFirstWithEmail()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "无邮箱", null);
        SeedContact("SUP1", "甲", "jia@a.com");
        SeedContact("SUP1", "乙", "yi@a.com");

        var list = NewService().ResolveRecipients("SUP1", null);

        var one = Assert.Single(list);
        Assert.Equal("甲", one.Name);
    }

    [Fact(DisplayName = "收件人：供应商无联系人返回空集合")]
    public void Resolve_NoContact_ReturnsEmpty()
    {
        TestDb.NewDb();

        Assert.Empty(NewService().ResolveRecipients("SUP1", null));
    }

    [Fact(DisplayName = "收件人：显式邮箱覆盖通讯录")]
    public void Resolve_ExplicitEmail_Overrides()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", "lisi@a.com", true);

        var list = NewService().ResolveRecipients("SUP1", "boss@b.com");

        var one = Assert.Single(list);
        Assert.Equal("boss@b.com", one.Email);
        Assert.Equal("boss@b.com", one.Name);
    }

    [Fact(DisplayName = "收件人：显式姓名按通讯录匹配出邮箱")]
    public void Resolve_ExplicitName_MatchesContact()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", "lisi@a.com", true);

        var list = NewService().ResolveRecipients("SUP1", "李四");

        var one = Assert.Single(list);
        Assert.Equal("lisi@a.com", one.Email);
    }

    [Fact(DisplayName = "收件人：显式姓名未命中通讯录时无邮箱")]
    public void Resolve_ExplicitName_NotMatched_NoEmail()
    {
        TestDb.NewDb();

        var list = NewService().ResolveRecipients("SUP1", "王五");

        var one = Assert.Single(list);
        Assert.Equal("王五", one.Name);
        Assert.True(one.Email.IsNullOrEmpty());
    }

    [Fact(DisplayName = "收件人：多个收件人支持中英文分号逗号并去重")]
    public void Resolve_MultipleTokens_Dedup()
    {
        TestDb.NewDb();

        var list = NewService().ResolveRecipients("SUP1", "a@x.com;b@x.com，a@x.com");

        Assert.Equal(2, list.Count);
    }

    [Theory(DisplayName = "收件人文本切分：空串与混合分隔符")]
    [InlineData("")]
    [InlineData(null)]
    public void SplitTokens_Empty(String text) => Assert.Empty(ReportSendService.SplitTokens(text));
    #endregion

    #region 二次确认与日志
    [Fact(DisplayName = "发送：未确认只预检，不投递不写日志")]
    public void Send_NotConfirmed_NoLog()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", "lisi@a.com", true);
        var channel = new FakeChannel("Screen");

        var outcome = NewService(channel).Send(NewCommand(confirmed: false));

        Assert.True(outcome.NeedsConfirm);
        Assert.True(outcome.CanSend);
        Assert.False(outcome.Success);
        Assert.Null(outcome.Log);
        Assert.False(channel.Dispatched);
        Assert.Empty(SendLog.FindAll());
    }

    [Fact(DisplayName = "发送：确认后落一条 SendLog 且字段完整")]
    public void Send_Confirmed_WritesLog()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", "lisi@a.com", true);

        var outcome = NewService().Send(NewCommand(confirmed: true));

        Assert.True(outcome.Success);
        Assert.False(outcome.NeedsConfirm);

        var logs = SendLog.FindAll();
        var log = Assert.Single(logs);
        Assert.Equal(1, log.OrderId);
        Assert.Equal("IQC-SEND-1", log.OrderNo);
        Assert.Equal("Screen", log.Channel);
        Assert.Equal("李四", log.Receiver);
        Assert.Equal("lisi@a.com", log.RecipientEmail);
        Assert.Equal("tester", log.Sender);
        Assert.Equal("Success", log.Status);
        Assert.Equal("Success", outcome.Log.Status);
        Assert.True(outcome.Log.Id > 0);
        Assert.True((DateTime.Now - log.SendTime).Duration() < TimeSpan.FromMinutes(1));
    }

    [Fact(DisplayName = "发送：确认但无联系人时拒绝发送且不落日志")]
    public void Send_Confirmed_NoContact_Rejected()
    {
        TestDb.NewDb();

        var outcome = NewService().Send(NewCommand(confirmed: true));

        Assert.False(outcome.CanSend);
        Assert.False(outcome.Success);
        Assert.Contains("未维护联系人", outcome.Message);
        Assert.Empty(SendLog.FindAll());
    }

    [Fact(DisplayName = "发送：联系人有名无邮箱时提示补邮箱")]
    public void Send_ContactWithoutEmail_Rejected()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", null, true);

        var outcome = NewService().Send(NewCommand(confirmed: false));

        Assert.False(outcome.CanSend);
        Assert.Contains("未填写邮箱", outcome.Message);
    }
    #endregion

    #region 渠道
    [Fact(DisplayName = "渠道：空值走默认 Screen")]
    public void Channel_Default_IsScreen()
    {
        var outcome = NewService().Send(NewCommand());

        Assert.Equal("Screen", outcome.Channel);
    }

    [Fact(DisplayName = "渠道：大小写不敏感")]
    public void Channel_CaseInsensitive()
    {
        var outcome = NewService().Send(NewCommand(channel: "SCREEN"));

        Assert.Equal("Screen", outcome.Channel);
    }

    [Fact(DisplayName = "渠道：未知渠道抛业务异常并列出可用渠道")]
    public void Channel_Unknown_Throws()
    {
        var ex = Assert.Throws<IqcBusinessException>(() => NewService().Send(NewCommand(channel: "Email")));

        Assert.Contains("不支持的发送渠道", ex.Message);
        Assert.Contains("Screen", ex.Message);
    }

    [Fact(DisplayName = "渠道：投递失败时日志记 Fail 与原因")]
    public void Channel_Fail_WritesFailLog()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", "lisi@a.com", true);
        var channel = new FakeChannel("Screen", new ReportDeliveryResult { Success = false, Message = "SMTP 拒绝连接" });

        var outcome = NewService(channel).Send(NewCommand(confirmed: true));

        Assert.False(outcome.Success);
        var log = Assert.Single(SendLog.FindAll());
        Assert.Equal("Fail", log.Status);
        Assert.Equal("SMTP 拒绝连接", log.Message);
    }

    [Fact(DisplayName = "渠道：投递抛异常不向上抛，转 Fail 日志")]
    public void Channel_Throw_WritesFailLog()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", "lisi@a.com", true);
        var channel = new FakeChannel("Screen", error: new InvalidOperationException("连接超时"));

        var outcome = NewService(channel).Send(NewCommand(confirmed: true));

        Assert.False(outcome.Success);
        Assert.Contains("连接超时", outcome.Message);
        var log = Assert.Single(SendLog.FindAll());
        Assert.Equal("Fail", log.Status);
        Assert.Contains("连接超时", log.Message);
    }

    [Fact(DisplayName = "渠道：需要附件时才渲染 PDF 并带上文件名")]
    public void Channel_RequiresAttachment_InvokesFactory()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", "lisi@a.com", true);
        var channel = new FakeChannel("Screen", requiresAttachment: true);
        var called = 0;

        var cmd = NewCommand(confirmed: true);
        cmd.AttachmentFactory = () =>
        {
            called++;
            return [1, 2, 3];
        };

        NewService(channel).Send(cmd);

        Assert.Equal(1, called);
        Assert.Equal(3, channel.LastContext.Attachment.Length);
        Assert.Equal("IQC-IQC-SEND-1.pdf", channel.LastContext.AttachmentName);
    }

    [Fact(DisplayName = "渠道：不需要附件时不渲染（Screen 省开销）")]
    public void Channel_NoAttachment_SkipsFactory()
    {
        TestDb.NewDb();
        SeedContact("SUP1", "李四", "lisi@a.com", true);
        var called = 0;

        var cmd = NewCommand(confirmed: true);
        cmd.AttachmentFactory = () => { called++; return [1]; };

        NewService().Send(cmd);

        Assert.Equal(0, called);
    }
    #endregion

    #region 通知内容
    [Fact(DisplayName = "通知内容：中文主题含单号与物料编码")]
    public void Compose_Zh_Subject()
    {
        var content = ReportMailComposer.Compose(BuildReport(), ReportLanguage.ZhCN);

        Assert.Contains("进货检验报告", content.Subject);
        Assert.Contains("IQC-SEND-1", content.Subject);
        Assert.Contains("M001", content.Subject);
    }

    [Fact(DisplayName = "通知内容：英文主题用英文标题")]
    public void Compose_En_Subject()
    {
        var content = ReportMailComposer.Compose(BuildReport(), ReportLanguage.EnUS);

        Assert.Contains("Incoming Inspection Report", content.Subject);
        Assert.DoesNotContain("进货检验报告", content.Subject);
    }

    [Fact(DisplayName = "通知内容：正文含供应商、结论与不合格项")]
    public void Compose_Body()
    {
        var content = ReportMailComposer.Compose(BuildReport(), ReportLanguage.ZhCN);

        Assert.Contains("测试供应商", content.Body);
        Assert.Contains("拒收", content.Body);
        Assert.Contains("D001", content.Body);
        Assert.Contains("1 项", content.Body);
    }

    private static InspectionReportDto BuildReport() => new()
    {
        OrderId = 1,
        OrderNo = "IQC-SEND-1",
        RCNumber = "RC-001",
        RCLineNo = 1,
        PONumber = "PO-001",
        POLineNo = "10",
        InspectCount = 1,
        ItemCode = "M001",
        ItemName = "测试物料",
        SupplierCode = "SUP1",
        SupplierName = "测试供应商",
        CreateUserName = "tester",
        Status = "Review",
        Disposition = "Reject",
        ItemCount = 2,
        FailItemCount = 1,
        Items =
        [
            new ReportItemDto { InspectItemCode = "D001", ItemName = "长度", Category = "Dimension", ItemResult = "Fail", FailCount = 1, SampleCount = 1 },
            new ReportItemDto { InspectItemCode = "V001", ItemName = "外观检查", Category = "Visual", ItemResult = "Pass" }
        ]
    };
    #endregion

    #region 端点契约
    [Fact(DisplayName = "发送端点：OrderId 非法返回 400")]
    public void Controller_InvalidOrderID_Returns400()
    {
        TestDb.NewDb();

        var result = new ReportController().Send(new ReportSendRequestDto { OrderId = 0 });

        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal(400, bad.StatusCode);
    }

    [Fact(DisplayName = "发送端点：检验单不存在返回 404")]
    public void Controller_MissingOrder_Returns404()
    {
        TestDb.NewDb();

        var result = new ReportController().Send(new ReportSendRequestDto { OrderId = 999999 });

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact(DisplayName = "发送端点：未确认返回预览且不写日志")]
    public void Controller_NotConfirmed_ReturnsPreview()
    {
        TestDb.NewDb();
        var id = SeedOrder();
        SeedContact("SUP1", "李四", "lisi@a.com", true);

        var result = new ReportController().Send(new ReportSendRequestDto { OrderId = id });

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ReportSendResultDto>(ok.Value);
        Assert.True(dto.NeedsConfirm);
        Assert.True(dto.CanSend);
        Assert.Equal("Screen", dto.Channel);
        Assert.Equal(0, dto.LogId);
        Assert.Single(dto.Recipients);
        Assert.NotNull(dto.Report);
        Assert.Empty(SendLog.FindAll());
    }

    [Fact(DisplayName = "发送端点：确认后写日志并返回日志编号")]
    public void Controller_Confirmed_WritesLog()
    {
        TestDb.NewDb();
        var id = SeedOrder();
        SeedContact("SUP1", "李四", "lisi@a.com", true);

        var result = new ReportController().Send(new ReportSendRequestDto { OrderId = id, Confirmed = true });

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ReportSendResultDto>(ok.Value);
        Assert.True(dto.Success);
        Assert.Equal("Success", dto.Status);
        Assert.True(dto.LogId > 0);
        Assert.Equal("李四", dto.Receiver);
        Assert.Single(SendLog.FindAll());
    }

    [Fact(DisplayName = "发送端点：确认但无联系人返回 400")]
    public void Controller_Confirmed_NoContact_Returns400()
    {
        TestDb.NewDb();
        var id = SeedOrder();

        var result = new ReportController().Send(new ReportSendRequestDto { OrderId = id, Confirmed = true });

        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Contains("未维护联系人", ((ApiError)bad.Value).Message);
    }

    [Fact(DisplayName = "发送端点：未知渠道返回 400")]
    public void Controller_UnknownChannel_Returns400()
    {
        TestDb.NewDb();
        var id = SeedOrder();

        var result = new ReportController().Send(new ReportSendRequestDto { OrderId = id, Channel = "Email" });

        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Contains("不支持的发送渠道", ((ApiError)bad.Value).Message);
    }

    private static Int32 SeedOrder()
    {
        var order = new InspectionOrder
        {
            OrderNo = "IQC-SEND-1",
            RCNumber = "RC-SEND-1",
            RCLineNo = 1,
            PONumber = "PO-001",
            POLineNo = "10",
            SequenceNo = 1,
            InspectCount = 1,
            ItemCode = "M001",
            SupplierCode = "SUP1",
            Status = "Review",
            Disposition = "Reject",
            CreateUserName = "tester",
            CreateTime = DateTime.Now,
            SubmitTime = DateTime.Now
        };
        order.Insert();

        return order.Id;
    }
    #endregion
}
