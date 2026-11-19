using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// REST/JSON 检验结果出口：<c>POST {BaseUrl}{PushPath}</c>，请求体 <c>{ "items": [ ... ] }</c>。
/// </summary>
/// <remarks>
/// 请求体刻意包一层 <c>items</c> 而不是裸数组：后续要加批次号、幂等键、签名时不必改上游解析。
/// 认证头与入向一致（<c>X-IQC-AppId</c> / <c>X-IQC-Token</c>），由上游校验。
/// </remarks>
public class RestResultSink : IResultSink
{
    #region 字段
    private readonly HttpClient _client;
    private readonly ResultPushOptions _options;
    #endregion

    #region 构造
    /// <summary>实例化 REST 检验结果出口。</summary>
    /// <param name="client">HTTP 客户端（由宿主注入，超时已按配置设置）。</param>
    /// <param name="options">回推配置。</param>
    public RestResultSink(HttpClient client, ResultPushOptions options)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }
    #endregion

    #region 属性
    /// <summary>出口名称。</summary>
    public String Name => "Rest";
    #endregion

    #region 推送
    /// <summary>推送一批检验结果。</summary>
    /// <param name="items">结果行集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    /// <exception cref="IqcBusinessException">上游返回非 2xx。</exception>
    public async Task PushAsync(IList<InspectionResultSyncItem> items, CancellationToken cancellationToken = default)
    {
        if (items == null || items.Count == 0) return;

        var url = BuildUrl();
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new ResultPushBatch { Items = items })
        };
        AddAuth(request);

        using var response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (body.Length > 200) body = body.Substring(0, 200) + "...";
        throw new IqcBusinessException($"回推检验结果失败：POST {url} 返回 HTTP {(Int32)response.StatusCode} {body}");
    }

    /// <summary>拼接回推地址。</summary>
    private String BuildUrl()
    {
        var path = _options.PushPath ?? String.Empty;
        if (!path.StartsWith("/", StringComparison.Ordinal)) path = "/" + path;

        return (_options.BaseUrl ?? String.Empty).TrimEnd('/') + path;
    }

    /// <summary>挂上游校验用的凭证头。</summary>
    private void AddAuth(HttpRequestMessage request)
    {
        if (!String.IsNullOrEmpty(_options.AppId))
            request.Headers.TryAddWithoutValidation("X-IQC-AppId", _options.AppId);
        if (!String.IsNullOrEmpty(_options.Token))
            request.Headers.TryAddWithoutValidation("X-IQC-Token", _options.Token);
    }
    #endregion
}
