using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// REST/JSON 收货单数据源：<c>GET {BaseUrl}{PullPath}?since=...&amp;pageIndex=...&amp;pageSize=...</c>。
/// </summary>
/// <remarks>
/// 请求头沿用外部接口的命名习惯（<c>X-IQC-AppId</c> / <c>X-IQC-Token</c>），只是方向相反——
/// 本系统调用上游时出示，由上游校验。响应解析与状态码判定统一走 <see cref="RestPullHelper"/>。
/// </remarks>
public class RestReceiptSource : IReceiptSource
{
    #region 字段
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
        const String action = "拉取收货单";

        var url = RestPullHelper.BuildUrl(_options.BaseUrl, _options.PullPath, since, pageIndex, pageSize);
        var body = await RestPullHelper.GetAsync(_client, url, _options.AppId, _options.Token, action, cancellationToken).ConfigureAwait(false);
        var page = RestPullHelper.ReadPage<ReceiptSyncItem>(body, url, action);

        return new ReceiptSyncPage { Total = page.Total, Items = page.Items };
    }
    #endregion
}
