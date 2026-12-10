using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.Log;

namespace NewLife.IQC.Services;

/// <summary>
/// 报告发送渠道（B3）。把「投递动作」与「业务编排」解耦：本期只实现 <see cref="ScreenReportChannel"/>，
/// 后续接 SMTP / 企微 / 钉钉只需新增一个实现并注册，不动 <see cref="ReportSendService"/> 与控制器。
/// </summary>
/// <remarks>
/// 渠道实现必须自己吞掉可预期的投递失败并返回 <see cref="ReportDeliveryResult.Success"/>=false，
/// 只有真正的程序异常才允许抛出（由服务层兜底记 Fail 日志）。
/// </remarks>
public interface IReportChannel
{
    /// <summary>渠道名（大小写不敏感匹配，用于请求参数）。</summary>
    String Name { get; }

    /// <summary>投递是否需要报告附件。为 false 时服务层不会渲染 PDF，省掉无谓的 CPU 开销。</summary>
    Boolean RequiresAttachment { get; }

    /// <summary>投递。</summary>
    /// <param name="context">投递上下文（收件人、主题、正文、可选附件）。</param>
    /// <returns>投递结果。</returns>
    ReportDeliveryResult Dispatch(ReportDeliveryContext context);
}

/// <summary>
/// 报告投递上下文。刻意只带基础类型，不引用 Web 层 DTO，保持 Services → Entities 单向依赖。
/// </summary>
public class ReportDeliveryContext
{
    /// <summary>检验单编号。</summary>
    public Int32 OrderId { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>主题。</summary>
    public String Subject { get; set; }

    /// <summary>正文（纯文本摘要）。</summary>
    public String Body { get; set; }

    /// <summary>收件邮箱（已去重，可能为空表示只做屏幕回执）。</summary>
    public IList<String> Emails { get; set; } = new List<String>();

    /// <summary>收件人姓名。</summary>
    public IList<String> ContactNames { get; set; } = new List<String>();

    /// <summary>附件文件名（如 <c>IQC-xxx.pdf</c>）。</summary>
    public String AttachmentName { get; set; }

    /// <summary>附件内容（仅 <see cref="IReportChannel.RequiresAttachment"/> 为 true 的渠道才有值）。</summary>
    public Byte[] Attachment { get; set; }
}

/// <summary>投递结果。</summary>
public class ReportDeliveryResult
{
    /// <summary>是否成功。</summary>
    public Boolean Success { get; set; }

    /// <summary>结果说明（失败原因会写入 SendLog.Message）。</summary>
    public String Message { get; set; }
}

/// <summary>
/// 屏幕回执渠道：不对外投递，仅把报告回给调用方并留一条发送日志。
/// </summary>
/// <remarks>
/// 本期默认渠道。它的存在让「发送」这条流程（收件人解析 → 二次确认 → 日志留痕）先跑通，
/// 后续换成 SMTP 时业务侧不需要任何改动。
/// </remarks>
public class ScreenReportChannel : IReportChannel
{
    /// <summary>渠道名。</summary>
    public const String ChannelName = "Screen";

    /// <summary>渠道名。</summary>
    public String Name => ChannelName;

    /// <summary>不需要附件。</summary>
    public Boolean RequiresAttachment => false;

    /// <summary>投递（屏幕回执恒成功）。</summary>
    /// <param name="context">投递上下文。</param>
    /// <returns>成功结果。</returns>
    public ReportDeliveryResult Dispatch(ReportDeliveryContext context) => new()
    {
        Success = true,
        Message = "屏幕回执已生成（渠道 Screen 不对外投递）",
    };
}

/// <summary>发送对象（解析后的一个收件人）。</summary>
public class ReportRecipient
{
    /// <summary>联系人姓名。</summary>
    public String Name { get; set; }

    /// <summary>邮箱（可能为空：显式指定了姓名但通讯录里没有该人）。</summary>
    public String Email { get; set; }

    /// <summary>是否主联系人。</summary>
    public Boolean IsPrimary { get; set; }
}

/// <summary>发送命令。</summary>
public class ReportSendCommand
{
    /// <summary>检验单编号。</summary>
    public Int32 OrderId { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>供应商编码（用于解析联系人）。</summary>
    public String SupplierCode { get; set; }

    /// <summary>渠道（空 = Screen）。</summary>
    public String Channel { get; set; }

    /// <summary>显式收件人（空 = 自动取供应商主联系人）。多个以分号或逗号分隔。</summary>
    public String Receiver { get; set; }

    /// <summary>是否已通过发送前二次确认。为 false 时只做预检，不投递、不落日志。</summary>
    public Boolean Confirmed { get; set; }

    /// <summary>主题。</summary>
    public String Subject { get; set; }

    /// <summary>正文。</summary>
    public String Body { get; set; }

    /// <summary>发送人（操作人）。</summary>
    public String Sender { get; set; }

    /// <summary>附件延迟工厂：只有渠道 <see cref="IReportChannel.RequiresAttachment"/> 为 true 时才会被调用。</summary>
    public Func<Byte[]> AttachmentFactory { get; set; }
}

/// <summary>发送结果。</summary>
public class ReportSendOutcome
{
    /// <summary>是否需要二次确认（本次只做预检，未投递）。</summary>
    public Boolean NeedsConfirm { get; set; }

    /// <summary>是否具备发送条件（收件人可解析且渠道可用）。</summary>
    public Boolean CanSend { get; set; }

    /// <summary>是否投递成功（仅已确认的调用有意义）。</summary>
    public Boolean Success { get; set; }

    /// <summary>实际使用的渠道。</summary>
    public String Channel { get; set; }

    /// <summary>主题。</summary>
    public String Subject { get; set; }

    /// <summary>解析出的收件人。</summary>
    public IList<ReportRecipient> Recipients { get; set; } = new List<ReportRecipient>();

    /// <summary>回执说明。</summary>
    public String Message { get; set; }

    /// <summary>发送日志（未投递时为 null）。</summary>
    public SendLog Log { get; set; }
}

/// <summary>
/// 报告发送服务（B3，FR-08）。三件事：按供应商联系人解析收件人、发送前二次确认、每次发送落一条
/// <see cref="SendLog"/>（成功与失败都落，失败带原因）。
/// </summary>
/// <remarks>
/// 二次确认由服务层强制：<see cref="ReportSendCommand.Confirmed"/> 为 false 时只返回预检结果，
/// 既不投递也不写日志——避免「点一下按钮就已经发给供应商」这种不可撤回的动作。
/// </remarks>
public class ReportSendService
{
    #region 字段
    private readonly Dictionary<String, IReportChannel> _channels = new(StringComparer.OrdinalIgnoreCase);
    #endregion

    #region 构造
    /// <summary>初始化报告发送服务。</summary>
    /// <param name="channels">渠道实现集合；不传则只注册屏幕回执渠道。</param>
    public ReportSendService(IEnumerable<IReportChannel> channels = null)
    {
        foreach (var channel in channels ?? new IReportChannel[] { new ScreenReportChannel() })
        {
            if (channel?.Name.IsNullOrWhiteSpace() ?? true) continue;
            _channels[channel.Name] = channel;
        }

        // 兜底：任何情况下至少有一个可用渠道，否则服务不可用
        if (_channels.Count == 0) _channels[ScreenReportChannel.ChannelName] = new ScreenReportChannel();
    }
    #endregion

    #region 渠道
    /// <summary>可用渠道名集合。</summary>
    public IList<String> ChannelNames => _channels.Keys.ToList();

    /// <summary>渠道是否需要附件。</summary>
    /// <param name="channel">渠道名（空 = 默认渠道）。</param>
    /// <returns>是否需要附件。</returns>
/// <exception cref="IqcBusinessException">请求的发送渠道未注册（当前可用渠道见异常文案）。</exception>
    public Boolean RequiresAttachment(String channel) => _channels[NormalizeChannel(channel)].RequiresAttachment;

    /// <summary>归一化渠道名：空取默认渠道，大小写不敏感匹配并返回注册时的规范名，未知抛业务异常。</summary>
    /// <param name="channel">请求渠道。</param>
    /// <returns>已注册的渠道名（规范大小写，便于落库与回显一致）。</returns>
    private String NormalizeChannel(String channel)
    {
        if (channel.IsNullOrWhiteSpace()) return ScreenReportChannel.ChannelName;

        var name = channel.Trim();
        foreach (var key in _channels.Keys)
        {
            if (String.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return key;
        }

        throw new IqcBusinessException($"不支持的发送渠道「{channel}」，当前可用：{String.Join("/", _channels.Keys)}");
    }
    #endregion

    #region 收件人解析
    /// <summary>
    /// 解析收件人。显式指定优先（含 @ 视为邮箱，否则按姓名匹配通讯录）；未指定时取供应商主联系人。
    /// </summary>
    /// <param name="supplierCode">供应商编码。</param>
    /// <param name="explicitReceiver">显式收件人，多个以分号或逗号分隔。</param>
    /// <returns>收件人集合；无法解析时返回空集合（由调用方决定是否拦截）。</returns>
    public IList<ReportRecipient> ResolveRecipients(String supplierCode, String explicitReceiver)
    {
        var contacts = LoadContacts(supplierCode);

        if (!explicitReceiver.IsNullOrWhiteSpace())
        {
            var list = new List<ReportRecipient>();
            foreach (var token in SplitTokens(explicitReceiver))
            {
                if (token.Contains('@'))
                {
                    list.Add(new ReportRecipient { Name = token, Email = token, IsPrimary = false });
                    continue;
                }

                var hit = contacts.FirstOrDefault(e => String.Equals(e.ContactName, token, StringComparison.OrdinalIgnoreCase));
                list.Add(hit == null
                    ? new ReportRecipient { Name = token }
                    : new ReportRecipient { Name = hit.ContactName, Email = hit.Email, IsPrimary = hit.IsPrimary });
            }

            return list;
        }

        // 自动：主联系人优先；没有主联系人则退回按 Id 升序第一条有邮箱的，避免群发给整个通讯录
        var primary = contacts.Where(e => e.IsPrimary && !e.Email.IsNullOrWhiteSpace()).OrderBy(e => e.Id).ToList();
        if (primary.Count > 0) return primary.Select(ToRecipient).ToList();

        var first = contacts.OrderBy(e => e.Id).FirstOrDefault(e => !e.Email.IsNullOrWhiteSpace());
        if (first != null) return new List<ReportRecipient> { ToRecipient(first) };

        // 全是空邮箱：仍返回一个联系人，让上层能给出「某某未填写邮箱」而非含糊的「没有联系人」
        var fallback = contacts.Where(e => e.IsPrimary).OrderBy(e => e.Id).FirstOrDefault()
            ?? contacts.OrderBy(e => e.Id).FirstOrDefault();
        return fallback == null ? new List<ReportRecipient>() : new List<ReportRecipient> { ToRecipient(fallback) };
    }

    /// <summary>读取供应商联系人（按供应商编码精确匹配）。</summary>
    /// <param name="supplierCode">供应商编码。</param>
    /// <returns>联系人集合；编码为空返回空集合。</returns>
    /// <remarks>
    /// 生成方法 <c>FindAllBySupplierCode</c> 走实体缓存（分钟级延迟）。收件人属于「马上就要发出去」的数据，
    /// 联系人刚在后台维护完却发不出去，会被当成系统故障；发送本身是低频动作，清一次缓存的代价可以忽略。
    /// </remarks>
    private static IList<SupplierContact> LoadContacts(String supplierCode)
    {
        if (supplierCode.IsNullOrWhiteSpace()) return new List<SupplierContact>();

        // Clear(null, true)：清空该实体的全部缓存项（key 传 null = 不限键，第二参 = 全量清理）
        SupplierContact.Meta.Cache.Clear(null, true);

        return SupplierContact.Finder.FindAllBySupplierCode(supplierCode.Trim()) ?? new List<SupplierContact>();
    }

    /// <summary>联系人实体转收件人。</summary>
    private static ReportRecipient ToRecipient(SupplierContact contact) => new()
    {
        Name = contact.ContactName.IsNullOrWhiteSpace() ? contact.Email : contact.ContactName,
        Email = contact.Email,
        IsPrimary = contact.IsPrimary,
    };

    /// <summary>按分号/逗号切分收件人文本（含中文标点），去空去重。</summary>
    /// <param name="text">收件人文本。</param>
    /// <returns>切分结果。</returns>
    public static IList<String> SplitTokens(String text)
    {
        if (text.IsNullOrWhiteSpace()) return new List<String>();

        return text.Split(new[] { ';', ',', '；', '，', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Trim())
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
    #endregion

    #region 发送
    /// <summary>
    /// 发送报告。未确认时只返回预检结果；确认后投递并落 <see cref="SendLog"/>。
    /// </summary>
    /// <param name="command">发送命令。</param>
    /// <returns>发送结果。</returns>
    /// <exception cref="ArgumentNullException">命令为空。</exception>
    /// <exception cref="IqcBusinessException">渠道不支持。</exception>
    public ReportSendOutcome Send(ReportSendCommand command)
    {
        if (command == null) throw new ArgumentNullException(nameof(command));

        var channelName = NormalizeChannel(command.Channel);
        var channel = _channels[channelName];

        var recipients = ResolveRecipients(command.SupplierCode, command.Receiver);
        var emails = recipients.Where(e => !e.Email.IsNullOrWhiteSpace())
            .Select(e => e.Email.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var outcome = new ReportSendOutcome
        {
            Channel = channelName,
            Subject = command.Subject,
            Recipients = recipients,
            CanSend = emails.Count > 0,
        };

        if (recipients.Count == 0)
            outcome.Message = $"未找到收件人：供应商 {command.SupplierCode} 未维护联系人，请先在「供应商联系人」中维护邮箱";
        else if (emails.Count == 0)
            outcome.Message = $"未找到收件人邮箱：联系人 {String.Join("、", recipients.Select(e => e.Name))} 均未填写邮箱";
        else
            outcome.Message = $"将经渠道 {channelName} 发送至 {recipients.Count} 位联系人：{String.Join("、", recipients.Select(e => e.Name))}";

        // 二次确认：未确认只回预检，不投递、不写日志
        if (!command.Confirmed)
        {
            outcome.NeedsConfirm = true;
            return outcome;
        }

        if (!outcome.CanSend) return outcome;

        var context = new ReportDeliveryContext
        {
            OrderId = command.OrderId,
            OrderNo = command.OrderNo,
            SupplierCode = command.SupplierCode,
            Subject = command.Subject,
            Body = command.Body,
            Emails = emails,
            ContactNames = recipients.Select(e => e.Name).ToList(),
        };
        if (channel.RequiresAttachment && command.AttachmentFactory != null)
        {
            context.Attachment = command.AttachmentFactory();
            context.AttachmentName = $"IQC-{command.OrderNo}.pdf";
        }

        ReportDeliveryResult result;
        try
        {
            result = channel.Dispatch(context) ?? new ReportDeliveryResult { Success = true, Message = "已完成" };
        }
        catch (Exception ex)
        {
            // 投递异常不能把整个请求打成 500：失败也要留痕，便于排查与重发
            XTrace.WriteException(ex);
            result = new ReportDeliveryResult { Success = false, Message = ex.Message };
        }

        var log = new SendLog
        {
            OrderId = command.OrderId,
            OrderNo = command.OrderNo,
            Channel = channelName,
            Receiver = Cut(String.Join(";", recipients.Select(e => e.Name)), 200),
            RecipientEmail = Cut(String.Join(";", emails), 300),
            Subject = Cut(command.Subject, 200),
            Sender = command.Sender,
            SendTime = DateTime.Now,
            Status = result.Success ? "Success" : "Fail",
            Message = Cut(result.Message, 500),
        };
        log.Insert();

        outcome.Success = result.Success;
        outcome.Log = log;
        outcome.Message = result.Success
            ? $"已发送（渠道 {channelName}）至 {recipients.Count} 位联系人：{String.Join("、", recipients.Select(e => e.Name))}"
            : $"发送失败：{result.Message}";

        return outcome;
    }

    /// <summary>按字段长度截断，避免数据库列溢出把日志写入打断。</summary>
    /// <param name="value">原值。</param>
    /// <param name="max">最大长度。</param>
    /// <returns>截断后的值。</returns>
    private static String Cut(String value, Int32 max)
    {
        if (value == null) return null;

        return value.Length <= max ? value : value[..max];
    }
    #endregion
}
