using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 主数据拉取服务（拉取模式，API-08 / API-09）：按水位向 ERP/OA 分页取供应商 / 物料，复用 Upsert 落库。
/// </summary>
/// <remarks>
/// <para>
/// 落库直接复用 <see cref="MasterDataSyncService"/>：推送模式（API-02/03）与本链路走同一段 Upsert，
/// 自然键幂等、本地质量字段保护边界、整批事务语义全部一致，不会出现「推过来的会保护、拉回来的会覆盖」。
/// </para>
/// <para>
/// 失败分级与收货单拉取一致：数据行问题（编码为空）由 Upsert 计入 Skipped；网络/协议级失败结束本次同步且**不推进水位**。
/// 每页一次 Upsert（而不是攒完所有页再写），让某一页写库失败时前面的批次已经落地，重试靠自然键幂等吸收。
/// </para>
/// </remarks>
public class MasterDataPullService
{
    #region 字段
    private readonly ISupplierPullSource _supplier;
    private readonly IItemMasterPullSource _itemMaster;
    private readonly MasterDataPullOptions _options;
    #endregion

    #region 构造
    /// <summary>实例化主数据拉取服务。</summary>
    /// <param name="supplier">供应商数据源。</param>
    /// <param name="itemMaster">物料数据源。</param>
    /// <param name="options">主数据拉取配置。</param>
    public MasterDataPullService(ISupplierPullSource supplier, IItemMasterPullSource itemMaster, MasterDataPullOptions options)
    {
        _supplier = supplier ?? throw new ArgumentNullException(nameof(supplier));
        _itemMaster = itemMaster ?? throw new ArgumentNullException(nameof(itemMaster));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }
    #endregion

    #region 结果
    /// <summary>主数据拉取结果。</summary>
    public class PullResult
    {
        /// <summary>本次拉取是否完成（false 表示未配置或网络/协议级失败，水位未推进）。</summary>
        public Boolean Success { get; set; }

        /// <summary>拉取对象：Supplier / ItemMaster。</summary>
        public String Target { get; set; }

        /// <summary>数据源名称。</summary>
        public String Source { get; set; }

        /// <summary>本次实际使用的时间起点。</summary>
        public DateTime? Since { get; set; }

        /// <summary>本次结束后写入的水位（成功后才有值）。</summary>
        public DateTime? LastSyncTime { get; set; }

        /// <summary>上游返回的条数（含跳过）。</summary>
        public Int32 Fetched { get; set; }

        /// <summary>新增条数。</summary>
        public Int32 Inserted { get; set; }

        /// <summary>更新条数。</summary>
        public Int32 Updated { get; set; }

        /// <summary>跳过条数（编码为空等无效行）。</summary>
        public Int32 Skipped { get; set; }

        /// <summary>耗时（毫秒）。</summary>
        public Int64 ElapsedMs { get; set; }

        /// <summary>结果说明（可直接展示给用户）。</summary>
        public String Message { get; set; }
    }
    #endregion

    #region 拉取
    /// <summary>拉取供应商主数据。</summary>
    /// <param name="since">显式指定起点（补拉历史/排障用）；为空时按水位推算。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>拉取结果。</returns>
    public Task<PullResult> PullSuppliersAsync(DateTime? since = null, CancellationToken cancellationToken = default) =>
        PullCoreAsync("Supplier", IntegrationState.SupplierLastSyncKey, IntegrationState.SupplierLastSummaryKey, "供应商", since,
            async (from, pageIndex, pageSize, ct) =>
            {
                var page = await _supplier.PullAsync(from, pageIndex, pageSize, ct).ConfigureAwait(false);
                return (page.Total, page.Items);
            },
            items => new MasterDataSyncService().SyncSuppliers(items),
            cancellationToken);

    /// <summary>拉取物料主数据。</summary>
    /// <param name="since">显式指定起点（补拉历史/排障用）；为空时按水位推算。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>拉取结果。</returns>
    public Task<PullResult> PullItemMastersAsync(DateTime? since = null, CancellationToken cancellationToken = default) =>
        PullCoreAsync("ItemMaster", IntegrationState.ItemMasterLastSyncKey, IntegrationState.ItemMasterLastSummaryKey, "物料", since,
            async (from, pageIndex, pageSize, ct) =>
            {
                var page = await _itemMaster.PullAsync(from, pageIndex, pageSize, ct).ConfigureAwait(false);
                return (page.Total, page.Items);
            },
            items => new MasterDataSyncService().SyncItemMasters(items),
            cancellationToken);

    /// <summary>翻页 + 逐页 Upsert + 推进水位的公共流程。</summary>
    private async Task<PullResult> PullCoreAsync<T>(String target, String lastKey, String summaryKey, String label,
        DateTime? since,
        Func<DateTime, Int32, Int32, CancellationToken, Task<(Int32 Total, IList<T> Items)>> pull,
        Func<IEnumerable<T>, MasterDataSyncResult> upsert,
        CancellationToken cancellationToken)
    {
        var result = new PullResult { Target = target, Source = target == "Supplier" ? _supplier.Name : _itemMaster.Name };

        if (!_options.IsConfigured)
        {
            result.Message = $"未配置上游地址（{MasterDataPullOptions.SectionName}:BaseUrl），无法拉取{label}主数据";
            return result;
        }

        var startedAt = DateTime.Now;
        var from = since ?? ResolveSince(lastKey, startedAt);
        result.Since = from;

        var pageSize = _options.PageSize > 0 ? _options.PageSize : 100;
        var maxPages = _options.MaxPages > 0 ? _options.MaxPages : 100;

        try
        {
            for (var pageIndex = 1; pageIndex <= maxPages; pageIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var (total, items) = await pull(from, pageIndex, pageSize, cancellationToken).ConfigureAwait(false);
                if (items == null || items.Count == 0) break;

                result.Fetched += items.Count;

                var synced = upsert(items);
                result.Inserted += synced.Inserted;
                result.Updated += synced.Updated;
                result.Skipped += synced.Skipped;

                // 不足一页或已达上游声明的总数 → 结束
                if (items.Count < pageSize) break;
                if (total > 0 && result.Fetched >= total) break;
            }

            result.Success = true;
            result.LastSyncTime = startedAt;
            IntegrationState.SetTime(lastKey, startedAt);
            result.Message = BuildMessage(label, result, from);
        }
        catch (OperationCanceledException)
        {
            result.Message = $"{label}主数据拉取已取消";
            result.ElapsedMs = (Int64)(DateTime.Now - startedAt).TotalMilliseconds;
            IntegrationState.Set(summaryKey, result.Message);
            throw;
        }
        catch (Exception ex)
        {
            // 网络/协议级失败：不推进水位，下次从同一起点重试（Upsert 自然键幂等，重复写入无副作用）
            result.Success = false;
            result.Message = ex.Message;
        }

        result.ElapsedMs = (Int64)(DateTime.Now - startedAt).TotalMilliseconds;
        IntegrationState.Set(summaryKey, result.Message);
        return result;
    }

    /// <summary>推算本次起点：上次水位（回退重叠窗口）→ 首次回溯天数。</summary>
    private DateTime ResolveSince(String lastKey, DateTime now)
    {
        var last = IntegrationState.GetTime(lastKey);
        if (last != null) return last.Value.AddMinutes(-Math.Max(0, _options.OverlapMinutes));

        var days = _options.InitialSinceDays > 0 ? _options.InitialSinceDays : 7;
        return now.AddDays(-days);
    }

    /// <summary>拼装结果说明。</summary>
    private static String BuildMessage(String label, PullResult result, DateTime since) =>
        $"自 {since:yyyy-MM-dd HH:mm} 起拉取 {result.Fetched} 条{label}主数据：新增 {result.Inserted}，更新 {result.Updated}，跳过 {result.Skipped}";
    #endregion
}
