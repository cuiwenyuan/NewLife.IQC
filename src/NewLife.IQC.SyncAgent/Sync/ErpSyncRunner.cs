using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NewLife;
using NewLife.IQC.SyncAgent.Config;
using NewLife.IQC.Contracts;
using NewLife.IQC.SyncAgent.Erp;
using NewLife.IQC.SyncAgent.Iqc;
using NewLife.Log;

namespace NewLife.IQC.SyncAgent.Sync;

/// <summary>一轮同步的结果摘要。</summary>
public class SyncSummary
{
    /// <summary>推送的供应商条数。</summary>
    public Int32 SupplierCount { get; set; }

    /// <summary>推送的料号条数。</summary>
    public Int32 ItemMasterCount { get; set; }

    /// <summary>推送成功的收货单数。</summary>
    public Int32 ReceiptCount { get; set; }

    /// <summary>IQC 侧新建的检验单数（幂等命中的单不计入）。</summary>
    public Int32 OrderCount { get; set; }

    /// <summary>失败单据数（单据级失败，不影响其他单）。</summary>
    public Int32 FailedCount { get; set; }

    /// <summary>失败明细（单号 + 原因）。</summary>
    public IList<String> Failures { get; set; } = new List<String>();

    /// <summary>本轮是否取到了数据。</summary>
    public Boolean AnyData => SupplierCount > 0 || ItemMasterCount > 0 || ReceiptCount > 0;

    /// <summary>可读摘要，写入日志与水位文件。</summary>
    public override String ToString()
    {
        if (!AnyData && FailedCount == 0) return "无增量数据";

        var text = $"供应商 {SupplierCount}、料号 {ItemMasterCount}、收货单 {ReceiptCount}（新建检验单 {OrderCount}）";
        if (FailedCount > 0) text += $"，失败 {FailedCount}";

        return text;
    }
}

/// <summary>一轮同步的编排。</summary>
/// <remarks>
/// <b>顺序固定为主数据先行</b>：供应商 → 料号 → 收货单。收货单行只带料号编码，
/// 若料号还没同步过去，IQC 侧建单时就匹配不到检验方案，整张单会被判失败。
/// <para>失败分两级，与 IQC 拉取模式口径一致：</para>
/// <list type="bullet">
/// <item><b>单据级</b>（400/404）：只记一条失败明细，继续处理下一单，本轮照常推进水位。
/// 这类是数据问题，卡住水位只会让后面所有单都进不来。</item>
/// <item><b>链路级</b>（401/403/5xx/网络）：立即终止本轮且<b>不推进水位</b>，
/// 修好凭证或网络后下一轮自动从同一位置重来（主数据 Upsert、收货单幂等键都扛得住重放）。</item>
/// </list>
/// </remarks>
public class ErpSyncRunner
{
    private readonly SyncAgentSetting _set;
    private readonly IqcClient _iqc;
    private readonly IErpSource _erp;
    private readonly SyncState _state;

    private Int32 _busy;

    /// <summary>实例化。</summary>
    /// <param name="set">配置。</param>
    /// <param name="iqc">IQC 客户端。</param>
    /// <param name="erp">ERP 取数源。</param>
    /// <param name="state">水位。</param>
    public ErpSyncRunner(SyncAgentSetting set, IqcClient iqc, IErpSource erp, SyncState state)
    {
        _set = set ?? throw new ArgumentNullException(nameof(set));
        _iqc = iqc ?? throw new ArgumentNullException(nameof(iqc));
        _erp = erp ?? throw new ArgumentNullException(nameof(erp));
        _state = state ?? throw new ArgumentNullException(nameof(state));
    }

    /// <summary>执行一轮同步。定时器与手工触发共用，内部用闸门防止重入。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>本轮摘要。</returns>
    public async Task<SyncSummary> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        // 定时器周期短于实际耗时、或运维同时点了「立即同步」时，第二路直接退出，避免同一水位被并发读取
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            throw new InvalidOperationException("上一轮同步尚未结束，本轮跳过");

        try
        {
            return await RunCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private async Task<SyncSummary> RunCoreAsync(CancellationToken cancellationToken)
    {
        // 水位统一用本机本地时间：与 ERP 表里的 UpdateTime 同源，不要换 UTC
        var now = DateTime.Now;
        var summary = new SyncSummary();

        XTrace.WriteLine("[同步] 开始，起点：供应商 {0:yyyy-MM-dd HH:mm:ss} / 料号 {1:yyyy-MM-dd HH:mm:ss} / 收货单 {2:yyyy-MM-dd HH:mm:ss}",
            Since(_state.SupplierLastTime, _set.SupplierInitialBackfillDays, _set.SupplierOverlapMinutes),
            Since(_state.ItemMasterLastTime, _set.ItemMasterInitialBackfillDays, _set.ItemMasterOverlapMinutes),
            Since(_state.ReceiptLastTime, _set.ReceiptInitialBackfillDays, _set.ReceiptOverlapMinutes));

        if (_set.EnableSupplier) await SyncSuppliersAsync(now, summary, cancellationToken).ConfigureAwait(false);
        if (_set.EnableItemMaster) await SyncItemMastersAsync(now, summary, cancellationToken).ConfigureAwait(false);
        if (_set.EnableReceipt) await SyncReceiptsAsync(now, summary, cancellationToken).ConfigureAwait(false);

        _state.LastRunTime = now;
        _state.LastResult = summary.ToString();
        _state.Save();

        XTrace.WriteLine("[同步] 完成：{0}", summary);
        foreach (var failure in summary.Failures) XTrace.WriteLine("[同步] 失败明细：{0}", failure);

        return summary;
    }

    private async Task SyncSuppliersAsync(DateTime now, SyncSummary summary, CancellationToken cancellationToken)
    {
        var since = Since(_state.SupplierLastTime, _set.SupplierInitialBackfillDays, _set.SupplierOverlapMinutes);
        var items = await _erp.ReadSuppliersAsync(since, cancellationToken).ConfigureAwait(false);
        if (items.Count == 0) return;

        // 分批推：单次请求体过大既慢又容易撞反向代理的体积限制
        foreach (var batch in Split(items, _set.BatchSize))
        {
            var result = await _iqc.PushSuppliersAsync(batch, cancellationToken).ConfigureAwait(false);
            summary.SupplierCount += batch.Count;
            XTrace.WriteLine("[同步] 供应商 {0} 条：新增 {1}、更新 {2}、跳过 {3}",
                batch.Count, result?.Inserted ?? 0, result?.Updated ?? 0, result?.Skipped ?? 0);
        }

        // 整批都成功才推进；中途链路失败会抛出，水位留在原地，下轮重来（Upsert 幂等）
        _state.SupplierLastTime = now;
        _state.Save();
    }

    private async Task SyncItemMastersAsync(DateTime now, SyncSummary summary, CancellationToken cancellationToken)
    {
        var since = Since(_state.ItemMasterLastTime, _set.ItemMasterInitialBackfillDays, _set.ItemMasterOverlapMinutes);
        var items = await _erp.ReadItemMastersAsync(since, cancellationToken).ConfigureAwait(false);
        if (items.Count == 0) return;

        foreach (var batch in Split(items, _set.BatchSize))
        {
            var result = await _iqc.PushItemMastersAsync(batch, cancellationToken).ConfigureAwait(false);
            summary.ItemMasterCount += batch.Count;
            XTrace.WriteLine("[同步] 料号 {0} 条：新增 {1}、更新 {2}、跳过 {3}",
                batch.Count, result?.Inserted ?? 0, result?.Updated ?? 0, result?.Skipped ?? 0);
        }

        _state.ItemMasterLastTime = now;
        _state.Save();
    }

    private async Task SyncReceiptsAsync(DateTime now, SyncSummary summary, CancellationToken cancellationToken)
    {
        var since = Since(_state.ReceiptLastTime, _set.ReceiptInitialBackfillDays, _set.ReceiptOverlapMinutes);
        var items = await _erp.ReadReceiptsAsync(since, cancellationToken).ConfigureAwait(false);
        if (items.Count == 0) return;

        foreach (var item in items)
        {
            // 单据级失败隔离：某张单数据有问题，不能拖累同批其他单
            try
            {
                var result = await _iqc.PushReceiptAsync(item, cancellationToken).ConfigureAwait(false);
                summary.ReceiptCount++;

                if (result != null && result.IsDuplicate)
                    XTrace.WriteLine("[同步] 收货单 {0} 幂等命中，跳过建单", item.RCNumber);
                else
                {
                    summary.OrderCount += result?.OrderNos?.Count ?? 0;
                    XTrace.WriteLine("[同步] 收货单 {0} 生成检验单 {1}", item.RCNumber,
                        result?.OrderNos == null ? "" : String.Join(",", result.OrderNos));
                }
            }
            catch (IqcApiException ex) when (!ex.IsChainFailure)
            {
                summary.FailedCount++;
                summary.Failures.Add($"{item.RCNumber}: {ex.Message}");
                XTrace.WriteLine("[同步] 收货单 {0} 失败：{1}", item.RCNumber, ex.Message);
            }
        }

        // 单据级失败也推进水位：这类问题重试无用，卡住只会让后续所有单都进不来
        _state.ReceiptLastTime = now;
        _state.Save();
    }

    /// <summary>本轮取数起点：水位为空时按回溯天数，否则回退重叠分钟数。</summary>
    /// <remarks>
    /// 三种数据各自可配独立时间范围（2026-12-04）：<paramref name="initialBackfillDays"/> /
    /// <paramref name="overlapMinutes"/> 传对应数据类型的覆盖值，&gt;0 时生效；
    /// 否则回退全局 <c>InitialBackfillDays</c> / <c>Overlap</c>（旧配置文件不含新节点时行为不变）。
    /// </remarks>
    private DateTime Since(DateTime last, Int32 initialBackfillDays, Int32 overlapMinutes)
    {
        if (last.Year < 2000)
        {
            var days = initialBackfillDays > 0 ? initialBackfillDays : (_set.InitialBackfillDays > 0 ? _set.InitialBackfillDays : 1);
            return DateTime.Now.AddDays(-days);
        }

        var minutes = overlapMinutes > 0 ? overlapMinutes : _set.Overlap;
        return last.AddMinutes(minutes > 0 ? -minutes : 0);
    }

    private static IEnumerable<List<T>> Split<T>(IList<T> source, Int32 size)
    {
        if (size < 1) size = 200;

        for (var i = 0; i < source.Count; i += size)
        {
            var count = Math.Min(size, source.Count - i);
            var batch = new List<T>(count);
            for (var j = 0; j < count; j++) batch.Add(source[i + j]);

            yield return batch;
        }
    }
}
