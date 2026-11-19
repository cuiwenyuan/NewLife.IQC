using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// REST/JSON 供应商数据源：<c>GET {BaseUrl}{SupplierPath}?since=...&amp;pageIndex=...&amp;pageSize=...</c>。
/// </summary>
/// <remarks>元素类型直接复用推送模式的 <see cref="SupplierSyncItem"/>，两条路一份字段定义。</remarks>
public class RestSupplierSource : ISupplierPullSource
{
    private readonly HttpClient _client;
    private readonly MasterDataPullOptions _options;

    /// <summary>实例化 REST 供应商数据源。</summary>
    /// <param name="client">HTTP 客户端。</param>
    /// <param name="options">主数据拉取配置。</param>
    public RestSupplierSource(HttpClient client, MasterDataPullOptions options)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>数据源名称。</summary>
    public String Name => "Rest";

    /// <summary>按时间水位翻页拉取供应商。</summary>
    /// <param name="since">时间水位（含）。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>一页供应商。</returns>
    /// <exception cref="IqcBusinessException">上游返回非 2xx 或响应结构无法识别。</exception>
    public async Task<SupplierSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
    {
        const String action = "拉取供应商主数据";

        var url = RestPullHelper.BuildUrl(_options.BaseUrl, _options.SupplierPath, since, pageIndex, pageSize);
        var body = await RestPullHelper.GetAsync(_client, url, _options.AppId, _options.Token, action, cancellationToken).ConfigureAwait(false);
        var page = RestPullHelper.ReadPage<SupplierSyncItem>(body, url, action);

        return new SupplierSyncPage { Total = page.Total, Items = page.Items };
    }
}

/// <summary>
/// REST/JSON 物料数据源：<c>GET {BaseUrl}{ItemMasterPath}?since=...&amp;pageIndex=...&amp;pageSize=...</c>。
/// </summary>
/// <remarks>元素类型直接复用推送模式的 <see cref="ItemMasterSyncItem"/>。</remarks>
public class RestItemMasterSource : IItemMasterPullSource
{
    private readonly HttpClient _client;
    private readonly MasterDataPullOptions _options;

    /// <summary>实例化 REST 物料数据源。</summary>
    /// <param name="client">HTTP 客户端。</param>
    /// <param name="options">主数据拉取配置。</param>
    public RestItemMasterSource(HttpClient client, MasterDataPullOptions options)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>数据源名称。</summary>
    public String Name => "Rest";

    /// <summary>按时间水位翻页拉取物料。</summary>
    /// <param name="since">时间水位（含）。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>一页物料。</returns>
    /// <exception cref="IqcBusinessException">上游返回非 2xx 或响应结构无法识别。</exception>
    public async Task<ItemMasterSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
    {
        const String action = "拉取物料主数据";

        var url = RestPullHelper.BuildUrl(_options.BaseUrl, _options.ItemMasterPath, since, pageIndex, pageSize);
        var body = await RestPullHelper.GetAsync(_client, url, _options.AppId, _options.Token, action, cancellationToken).ConfigureAwait(false);
        var page = RestPullHelper.ReadPage<ItemMasterSyncItem>(body, url, action);

        return new ItemMasterSyncPage { Total = page.Total, Items = page.Items };
    }
}
