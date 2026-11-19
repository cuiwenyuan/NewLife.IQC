using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.SyncAgent.Config;
using NewLife.IQC.SyncAgent.Contracts;

namespace NewLife.IQC.SyncAgent.Iqc;

/// <summary>IQC 对外接口客户端（API-00 / API-02 / API-03）。</summary>
/// <remarks>
/// 只封装 Agent 需要的写接口，不实现 API-04 查询与 API-05 取消——那是 IQC 侧或二期的职责。
/// 认证用请求头 <c>X-IQC-AppId</c> + <c>X-IQC-Token</c>，与会话无关，可无人值守调用。
/// <para>★ 序列化统一 camelCase：<c>RCNumber</c> → <c>rcNumber</c>、<c>RCLineNo</c> → <c>rcLineNo</c>。
/// 服务端 ASP.NET Core 默认就是这个策略，不要手工拼 JSON 字符串。</para>
/// </remarks>
public class IqcClient : IDisposable
{
    private readonly HttpClient _client;
    private readonly String _appId;
    private readonly String _token;

    /// <summary>序列化选项。契约测试会直接引用它做快照比对。</summary>
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        // 中文不转义成 \uXXXX，便于在 IQC 的接口日志里直接阅读请求体
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters = { new LenientDateTimeConverter() },
    };

    /// <summary>按配置实例化。</summary>
    /// <param name="set">同步代理配置。</param>
    public IqcClient(SyncAgentSetting set)
        : this(set.IqcServer, set.AppId, set.Token, set.Timeout, null) { }

    /// <summary>实例化。</summary>
    /// <param name="server">IQC 服务地址，如 <c>http://iqc.local:8080</c>。</param>
    /// <param name="appId">应用标识。</param>
    /// <param name="token">访问令牌。</param>
    /// <param name="timeout">超时秒数，小于等于 0 时取 30。</param>
    /// <param name="handler">自定义消息处理器，仅测试注入用；为 null 时使用默认。</param>
    public IqcClient(String server, String appId, String token, Int32 timeout = 30, HttpMessageHandler handler = null)
    {
        if (String.IsNullOrWhiteSpace(server)) throw new ArgumentNullException(nameof(server));

        _appId = appId;
        _token = token;

        var baseUri = server.TrimEnd('/') + "/";
        _client = handler != null ? new HttpClient(handler, false) : new HttpClient();
        _client.BaseAddress = new Uri(baseUri, UriKind.Absolute);
        _client.Timeout = TimeSpan.FromSeconds(timeout > 0 ? timeout : 30);
    }

    /// <summary>推送收货单（API-00）。一行收货单在 IQC 侧生成一张待检验单。</summary>
    /// <param name="item">收货单（抬头 + 行）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>建单结果；<c>IsDuplicate=true</c> 表示幂等命中，此前已推送过。</returns>
    public Task<ReceiptGenResult> PushReceiptAsync(ReceiptSyncItem item, CancellationToken cancellationToken = default)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));

        return SendAsync<ReceiptGenResult>(HttpMethod.Post, "api/integrations/receipts", item, cancellationToken);
    }

    /// <summary>批量推送供应商主数据（API-02）。自然键 Upsert，不覆盖 IQC 侧联系人等本地字段。</summary>
    /// <param name="items">供应商集合，调用方负责按批切分。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>新增/更新/跳过统计。</returns>
    public Task<MasterDataSyncResult> PushSuppliersAsync(IList<SupplierSyncItem> items, CancellationToken cancellationToken = default)
    {
        if (items == null) throw new ArgumentNullException(nameof(items));

        return SendAsync<MasterDataSyncResult>(HttpMethod.Post, "api/integrations/suppliers", items, cancellationToken);
    }

    /// <summary>批量推送料号主数据（API-03）。自然键 Upsert，不覆盖 IQC 侧质量字段。</summary>
    /// <param name="items">料号集合，调用方负责按批切分。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>新增/更新/跳过统计。</returns>
    public Task<MasterDataSyncResult> PushItemMastersAsync(IList<ItemMasterSyncItem> items, CancellationToken cancellationToken = default)
    {
        if (items == null) throw new ArgumentNullException(nameof(items));

        return SendAsync<MasterDataSyncResult>(HttpMethod.Post, "api/integrations/item-masters", items, cancellationToken);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, String path, Object body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("X-IQC-AppId", _appId ?? "");
        request.Headers.TryAddWithoutValidation("X-IQC-Token", _token ?? "");
        if (body != null)
        {
            var json = JsonSerializer.Serialize(body, body.GetType(), JsonOptions);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        String text;
        HttpResponseMessage response;
        try
        {
            response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // 连不上 / 超时：归为链路级失败，statusCode=0
            throw new IqcApiException(0, $"调用 IQC 接口失败：{ex.Message}", null, ex);
        }

        using (response)
        {
            text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                throw BuildException((Int32)response.StatusCode, text);
        }

        if (String.IsNullOrWhiteSpace(text)) return default;

        return JsonSerializer.Deserialize<T>(text, JsonOptions);
    }

    private static IqcApiException BuildException(Int32 statusCode, String text)
    {
        var message = $"IQC 返回 HTTP {statusCode}";
        try
        {
            // 服务端错误体统一为 {"code":400,"message":"..."}，取 message 作为可读原因
            var err = JsonSerializer.Deserialize<ApiError>(text, JsonOptions);
            if (err != null && !String.IsNullOrWhiteSpace(err.Message)) message = err.Message;
        }
        catch (JsonException)
        {
            // 非约定体（如反向代理返回的 HTML 错误页），退回原始文本，截断避免刷屏
            if (!String.IsNullOrWhiteSpace(text)) message = $"IQC 返回 HTTP {statusCode}：{Truncate(text, 300)}";
        }

        return new IqcApiException(statusCode, message, text);
    }

    private static String Truncate(String text, Int32 max) => text.Length <= max ? text : text.Substring(0, max) + "...";

    /// <summary>释放内部 HttpClient。</summary>
    public void Dispose() => _client?.Dispose();
}

/// <summary>
/// 宽容的日期转换器。
/// </summary>
/// <remarks>
/// IQC 的<b>请求</b>接受 ISO 格式（<c>2026-11-19T15:00:00</c>），但<b>响应</b>回来的是
/// <c>2026-11-19 15:00:00</c>（空格，不是 T）；System.Text.Json 的 ISO 解析器只认 T，直接反序列化会抛异常。
/// 另外未赋值的日期在响应里表现为 <c>0001-01-01 00:00:00</c> 而不是 null。
/// 这里两种格式都认，写出时统一用 ISO。
/// </remarks>
internal sealed class LenientDateTimeConverter : JsonConverter<DateTime>
{
    private static readonly String[] _formats =
    [
        "yyyy-MM-dd'T'HH:mm:ss",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss.FFFFFFF",
        "yyyy-MM-dd",
    ];

    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        if (String.IsNullOrWhiteSpace(text)) return default;

        if (DateTime.TryParseExact(text, _formats, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var dt))
            return dt;

        return DateTime.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString("yyyy-MM-dd'T'HH:mm:ss"));
}
