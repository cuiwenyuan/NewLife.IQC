using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities;
using NewLife.IQC.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 收货单拉取同步服务（拉取模式，API-07）：按水位向 ERP/OA 分页取收货单，逐单生成检验单。
/// </summary>
/// <remarks>
/// <para>流程：解析水位 → 逐页 <see cref="IReceiptSource.PullAsync"/> → 逐单 <see cref="ReceiptService.Import"/> → 推进水位。</para>
/// <para>
/// 失败处理分两层：单据级失败（料号缺主数据）只计数并收集明细，不中断整批；
/// 无方案行已降级建空单（2026-12-04 用户定调，与前端「首次手动设置」口径一致），不再失败；
/// 网络/协议级失败直接结束本次同步，**且不推进水位**，下次（手动或定时）从同一起点重试。
/// </para>
/// <para>
/// 水位采用「本次开始时刻」而不是「最后一单的时间」，配合 <see cref="ReceiptSyncOptions.OverlapMinutes"/>
/// 回退窗口，保证同步过程中新进来的单据不会被跳过；重叠部分靠收货单号幂等去重。
/// </para>
/// <para>
/// 注意：单据级失败不会阻止水位推进（否则一条缺方案的单会永久卡住整条链路）。
/// 失败明细会写进 <c>SysParam.ReceiptSync.LastSummary</c>，补齐方案后可用 <c>since</c> 参数重拉该时间段。
/// </para>
/// </remarks>
public class ReceiptSyncService
{
    #region 字段
    private readonly IReceiptSource _source;
    private readonly ReceiptSyncOptions _options;
    #endregion

    #region 构造
    /// <summary>实例化收货单拉取同步服务。</summary>
    /// <param name="source">收货单数据源。</param>
    /// <param name="options">同步配置。</param>
    public ReceiptSyncService(IReceiptSource source, ReceiptSyncOptions options)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }
    #endregion

    #region 结果
    /// <summary>收货单同步结果。</summary>
    public class SyncResult
    {
        /// <summary>本次同步是否完成（false 表示网络/协议级失败，水位未推进）。</summary>
        public Boolean Success { get; set; }

        /// <summary>数据源名称。</summary>
        public String Source { get; set; }

        /// <summary>本次实际使用的时间起点。</summary>
        public DateTime? Since { get; set; }

        /// <summary>本次结束后写入的水位（成功后才有值）。</summary>
        public DateTime? LastSyncTime { get; set; }

        /// <summary>上游返回的单据总数（含重复）。</summary>
        public Int32 Fetched { get; set; }

        /// <summary>新建检验单的收货单数。</summary>
        public Int32 Created { get; set; }

        /// <summary>幂等命中（已存在）而跳过的收货单数。</summary>
        public Int32 Duplicated { get; set; }

        /// <summary>失败的单据数。</summary>
        public Int32 Failed { get; set; }

        /// <summary>本次生成的检验单号（供前端提示「去继续检验」）。</summary>
        public IList<String> OrderNos { get; set; } = new List<String>();

        /// <summary>失败明细（单据号 + 原因）。</summary>
        public IList<SyncFailure> Failures { get; set; } = new List<SyncFailure>();

        /// <summary>耗时（毫秒）。</summary>
        public Int64 ElapsedMs { get; set; }

        /// <summary>结果说明（可直接展示给用户）。</summary>
        public String Message { get; set; }
    }
    #endregion

    #region 同步
    /// <summary>执行一次收货单拉取同步。</summary>
    /// <param name="since">显式指定起点（补拉历史/排障用）；为空时按水位推算。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>同步结果。</returns>
    public async Task<SyncResult> SyncAsync(DateTime? since = null, CancellationToken cancellationToken = default)
    {
        var result = new SyncResult { Source = _source.Name };

        if (!_options.IsConfigured)
        {
            result.Message = $"未配置上游地址（{ReceiptSyncOptions.SectionName}:BaseUrl），无法拉取收货单";
            return result;
        }

        var startedAt = DateTime.Now;
        var from = since ?? ResolveSince(startedAt);
        result.Since = from;

        var pageSize = _options.PageSize > 0 ? _options.PageSize : 50;
        var maxPages = _options.MaxPages > 0 ? _options.MaxPages : 200;
        var receiptService = new ReceiptService(_options.MaxSampleCount > 0 ? _options.MaxSampleCount : 10);

        try
        {
            for (var pageIndex = 1; pageIndex <= maxPages; pageIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var page = await _source.PullAsync(from, pageIndex, pageSize, cancellationToken).ConfigureAwait(false);
                var items = page?.Items;
                if (items == null || items.Count == 0) break;

                foreach (var item in items)
                {
                    result.Fetched++;
                    ImportOne(receiptService, item, result);
                }

                // 不足一页或已达上游声明的总数 → 结束
                if (items.Count < pageSize) break;
                if (page.Total > 0 && result.Fetched >= page.Total) break;
            }

            result.Success = true;
            result.LastSyncTime = startedAt;
            IntegrationState.SetTime(IntegrationState.ReceiptLastSyncKey, startedAt);
        }
        catch (OperationCanceledException)
        {
            result.Message = "同步已取消";
            result.ElapsedMs = (Int64)(DateTime.Now - startedAt).TotalMilliseconds;
            IntegrationState.Set(IntegrationState.ReceiptLastSummaryKey, result.Message);
            throw;
        }
        catch (Exception ex)
        {
            // 网络/协议级失败：不推进水位，下次从同一起点重试
            result.Success = false;
            result.Message = ex.Message;
        }

        result.ElapsedMs = (Int64)(DateTime.Now - startedAt).TotalMilliseconds;
        if (result.Success) result.Message = BuildMessage(result, from);

        IntegrationState.Set(IntegrationState.ReceiptLastSummaryKey, result.Message);
        return result;
    }

    /// <summary>单条收货单落库，异常只记明细不中断整批。</summary>
    private static void ImportOne(ReceiptService receiptService, ReceiptSyncItem item, SyncResult result)
    {
        var key = item?.RCNumber;
        try
        {
            if (item == null || String.IsNullOrWhiteSpace(item.RCNumber))
                throw new ArgumentException("上游返回的收货单缺少 RCNumber");

            // 先按单号判重：上游若未提供 ExternalReceiptId，仅靠实体幂等会撞唯一索引并报错刷屏。
            // 事务回滚过的单不会留下 Receipt 行，因此这里的跳过只针对「已成功建单」的单据，失败单仍会重试。
            var rcNumber = item.RCNumber.Trim();
            if (Receipt.FindByRCNumber(rcNumber) != null)
            {
                result.Duplicated++;
                return;
            }

            var gen = receiptService.Import(item);
            if (gen.IsDuplicate)
            {
                result.Duplicated++;
                return;
            }

            result.Created++;
            foreach (var order in gen.Orders) result.OrderNos.Add(order.OrderNo);
        }
        catch (Exception ex)
        {
            result.Failed++;
            result.Failures.Add(new SyncFailure { Key = key, Message = ex.Message });
        }
    }

    /// <summary>推算本次起点：显式水位 → 上次水位（回退重叠窗口）→ 首次回溯天数。</summary>
    private DateTime ResolveSince(DateTime now)
    {
        var last = IntegrationState.GetTime(IntegrationState.ReceiptLastSyncKey);
        if (last != null) return last.Value.AddMinutes(-Math.Max(0, _options.OverlapMinutes));

        var days = _options.InitialSinceDays > 0 ? _options.InitialSinceDays : 7;
        return now.AddDays(-days);
    }

    /// <summary>拼装结果说明。</summary>
    private static String BuildMessage(SyncResult result, DateTime since)
    {
        var sb = new StringBuilder();
        sb.Append($"自 {since:yyyy-MM-dd HH:mm} 起拉取 {result.Fetched} 张收货单：新建 {result.Created}，跳过（已存在）{result.Duplicated}");
        if (result.Failed > 0)
        {
            sb.Append($"，失败 {result.Failed}");
            var first = result.Failures.FirstOrDefault();
            if (first != null) sb.Append($"（首个失败：{first.Key} {first.Message}）");
            sb.Append("。补齐方案后可用 since 参数补拉该时间段");
        }

        return sb.ToString();
    }
    #endregion
}
