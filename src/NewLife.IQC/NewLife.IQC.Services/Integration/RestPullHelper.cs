using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 拉取模式（IQC 调上游）的 REST 公共件：拼地址、带凭证、判状态码、解析分页体。
/// </summary>
/// <remarks>
/// 收货单 / 供应商 / 物料三条拉取链路的请求形状完全一致，差别只在「路径」与「元素类型」，
/// 因此抽到这里。新增加一种拉取（如检验方案）时只需要一个数据源类，不用再抄一遍解析。
/// <para>
/// 响应体接受两种形态，避免上游为分页与否写两套接口：
/// <c>{ "total": 12, "items": [ ... ] }</c> 或裸数组 <c>[ ... ]</c>；
/// 命名忽略大小写，camelCase / PascalCase 都能读。
/// </para>
/// </remarks>
internal static class RestPullHelper
{
    /// <summary>JSON 解析选项：忽略大小写，兼容 camelCase / PascalCase 两种命名。</summary>
    private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>分页解析结果。</summary>
    /// <typeparam name="T">元素类型。</typeparam>
    internal class PullPage<T> where T : class
    {
        /// <summary>上游声明的总条数（0 表示未知，按本页条数推断）。</summary>
        public Int32 Total { get; set; }

        /// <summary>当前页元素。</summary>
        public IList<T> Items { get; set; } = new List<T>();
    }

    /// <summary>拼接拉取地址。</summary>
    /// <param name="baseUrl">基地址（末尾斜杠可有可无）。</param>
    /// <param name="path">相对路径（开头斜杠可有可无）。</param>
    /// <param name="since">时间水位（含）。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <returns>完整 URL。</returns>
    public static String BuildUrl(String baseUrl, String path, DateTime since, Int32 pageIndex, Int32 pageSize)
    {
        path ??= String.Empty;
        if (!path.StartsWith("/", StringComparison.Ordinal)) path = "/" + path;

        var at = since.ToString("yyyy-MM-ddTHH:mm:ss");
        return $"{(baseUrl ?? String.Empty).TrimEnd('/')}{path}?since={Uri.EscapeDataString(at)}&pageIndex={pageIndex}&pageSize={pageSize}";
    }

    /// <summary>挂上游校验用的凭证头（未配置则不挂，便于对接内网免认证的临时接口）。</summary>
    /// <param name="request">请求。</param>
    /// <param name="appId">上游分配的 appId。</param>
    /// <param name="token">上游分配的 Token。</param>
    public static void AddAuth(HttpRequestMessage request, String appId, String token)
    {
        if (!String.IsNullOrEmpty(appId))
            request.Headers.TryAddWithoutValidation("X-IQC-AppId", appId);
        if (!String.IsNullOrEmpty(token))
            request.Headers.TryAddWithoutValidation("X-IQC-Token", token);
    }

    /// <summary>发起 GET 并返回响应体；非 2xx 抛 <see cref="IqcBusinessException"/>。</summary>
    /// <param name="client">HTTP 客户端。</param>
    /// <param name="url">完整地址。</param>
    /// <param name="appId">上游分配的 appId。</param>
    /// <param name="token">上游分配的 Token。</param>
    /// <param name="action">动作名（拼进错误消息，如「拉取收货单」）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>响应体文本。</returns>
    /// <remarks>链路级失败必须抛出而不是返回空页，服务层据此保留水位、下次重试。</remarks>
    /// <exception cref="IqcBusinessException">上游返回非 2xx（消息含状态码与截断后的响应体）。</exception>
    public static async Task<String> GetAsync(HttpClient client, String url, String appId, String token,
        String action, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddAuth(request, appId, token);

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new IqcBusinessException(
                $"{action}失败：GET {url} 返回 HTTP {(Int32)response.StatusCode} {Truncate(body)}");

        return body;
    }

    /// <summary>解析分页响应（对象含 items，或裸数组）。</summary>
    /// <typeparam name="T">元素类型。</typeparam>
    /// <param name="body">响应体。</param>
    /// <param name="url">请求地址（拼进错误消息）。</param>
    /// <param name="action">动作名。</param>
    /// <returns>分页结果。</returns>
    /// <exception cref="IqcBusinessException">响应结构无法识别。</exception>
    public static PullPage<T> ReadPage<T>(String body, String url, String action) where T : class
    {
        var page = new PullPage<T>();
        if (String.IsNullOrWhiteSpace(body)) return page;

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            var list = JsonSerializer.Deserialize<List<T>>(root.GetRawText(), _json) ?? new List<T>();
            page.Items = list;
            page.Total = list.Count;
            return page;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            if (TryGet(root, "total", out var total) && total.ValueKind == JsonValueKind.Number)
                page.Total = total.GetInt32();

            if (!TryGet(root, "items", out var items) || items.ValueKind != JsonValueKind.Array)
                throw new IqcBusinessException($"{action}失败：{url} 的响应缺少 items 数组（应为 {{ total, items }} 或数组）");

            page.Items = JsonSerializer.Deserialize<List<T>>(items.GetRawText(), _json) ?? new List<T>();
            if (page.Total <= 0) page.Total = page.Items.Count;
            return page;
        }

        throw new IqcBusinessException($"{action}失败：{url} 的响应不是合法的 JSON 对象或数组");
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
}
