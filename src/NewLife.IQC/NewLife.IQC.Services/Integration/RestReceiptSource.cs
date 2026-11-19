using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// REST/JSON 收货单数据源：<c>GET {BaseUrl}{PullPath}?since=...&amp;pageIndex=...&amp;pageSize=...</c>。
/// </summary>
/// <remarks>
/// 请求头沿用外部接口的命名习惯（<c>X-IQC-AppId</c> / <c>X-IQC-Token</c>），只是方向相反——
/// 本系统调用上游时出示，由上游校验。
/// <para>响应体接受两种形态，避免上游为分页与否写两套接口：</para>
/// <list type="bullet">
///   <item><description><c>{ "total": 12, "items": [ ... ] }</c>（推荐，可分页）</description></item>
///   <item><description><c>[ { ... }, { ... } ]</c>（不分页，一次性返回）</description></item>
/// </list>
/// 两类 JSON 均按 <c>camelCase</c> 优先、忽略大小写解析，故上游返回 PascalCase 也能读。
/// </remarks>
public class RestReceiptSource : IReceiptSource
{
    #region 字段
    /// <summary>JSON 解析选项：忽略大小写，兼容 camelCase / PascalCase 两种命名。</summary>
    private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _client;
    private readonly ReceiptSyncOptions _options;
    #endregion

    #region 构造
    /// <summary>实例化 REST 收货单数据源。</summary>
    /// <param name="client">HTTP 客户端（由宿主注入，超时已按配置设置）。</param>
    /// <param name="options">同步配置。</param>
    public RestReceiptSource(HttpClient client, ReceiptSyncOptions options)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }
    #endregion

    #region 属性
    /// <summary>数据源名称。</summary>
    public String Name => "Rest";
    #endregion

    #region 拉取
    /// <summary>按时间水位翻页拉取收货单。</summary>
    /// <param name="since">时间水位（含）。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>一页收货单。</returns>
    /// <exception cref="IqcBusinessException">上游返回非 2xx 或响应结构无法识别。</exception>
    public async Task<ReceiptSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
    {
        var url = BuildUrl(since, pageIndex, pageSize);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddAuth(request);

        String body;
        using (var response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false))
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new IqcBusinessException(
                    $"拉取收货单失败：GET {url} 返回 HTTP {(Int32)response.StatusCode} {Truncate(body)}");
        }

        return ParsePage(body, url);
    }

    /// <summary>拼接拉取地址。</summary>
    private String BuildUrl(DateTime since, Int32 pageIndex, Int32 pageSize)
    {
        var path = _options.PullPath ?? String.Empty;
        if (!path.StartsWith("/", StringComparison.Ordinal)) path = "/" + path;

        var baseUrl = (_options.BaseUrl ?? String.Empty).TrimEnd('/');
        var at = since.ToString("yyyy-MM-ddTHH:mm:ss");
        return $"{baseUrl}{path}?since={Uri.EscapeDataString(at)}&pageIndex={pageIndex}&pageSize={pageSize}";
    }

    /// <summary>挂上游校验用的凭证头（未配置则不挂，便于对接内网免认证的临时接口）。</summary>
    private void AddAuth(HttpRequestMessage request)
    {
        if (!String.IsNullOrEmpty(_options.AppId))
            request.Headers.TryAddWithoutValidation("X-IQC-AppId", _options.AppId);
        if (!String.IsNullOrEmpty(_options.Token))
            request.Headers.TryAddWithoutValidation("X-IQC-Token", _options.Token);
    }
    #endregion

    #region 解析
    /// <summary>解析上游响应：对象（含 items）或裸数组两种形态。</summary>
    private static ReceiptSyncPage ParsePage(String body, String url)
    {
        if (String.IsNullOrWhiteSpace(body))
            return new ReceiptSyncPage();

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            var list = JsonSerializer.Deserialize<List<ReceiptSyncItem>>(root.GetRawText(), _json) ?? new List<ReceiptSyncItem>();
            return new ReceiptSyncPage { Total = list.Count, Items = list };
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            var total = 0;
            if (TryGet(root, "total", out var t) && t.ValueKind == JsonValueKind.Number) total = t.GetInt32();

            if (!TryGet(root, "items", out var items) || items.ValueKind != JsonValueKind.Array)
                throw new IqcBusinessException($"拉取收货单失败：{url} 的响应缺少 items 数组（应为 {{ total, items }} 或数组）");

            var list = JsonSerializer.Deserialize<List<ReceiptSyncItem>>(items.GetRawText(), _json) ?? new List<ReceiptSyncItem>();
            return new ReceiptSyncPage { Total = total > 0 ? total : list.Count, Items = list };
        }

        throw new IqcBusinessException($"拉取收货单失败：{url} 的响应不是合法的 JSON 对象或数组");
    }

    /// <summary>按 camelCase / PascalCase 两种写法取属性。</summary>
    private static Boolean TryGet(JsonElement root, String name, out JsonElement value)
    {
        if (root.TryGetProperty(name, out value)) return true;

        var pascal = name.Length == 0 ? name : Char.ToUpperInvariant(name[0]) + name.Substring(1);
        return root.TryGetProperty(pascal, out value);
    }

    /// <summary>截断响应体用于错误提示，避免把整页数据塞进异常消息。</summary>
    private static String Truncate(String text)
    {
        if (String.IsNullOrEmpty(text)) return String.Empty;
        return text.Length <= 200 ? text : text.Substring(0, 200) + "...";
    }
    #endregion
}
