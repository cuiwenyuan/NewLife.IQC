using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Contracts;
using XCode;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 检验结果回推服务（出向，API-07）：把已判定/已审核的检验单批量推给 ERP/OA。
/// </summary>
/// <remarks>
/// <para>
/// 增量口径：<c>Status ∈ {Review, Completed}</c> 且 <c>UpdateTime &gt; 水位</c>。
/// 用 <c>UpdateTime</c> 而不是 <c>SubmitTime</c>，是为了让「审核后改了处置结论」「作废」这类二次变更也能推出去。
/// </para>
/// <para>
/// 推送成功才推进水位；失败整批不推水位，下次重推（上游须按检验单号幂等覆盖）。
/// 单张单据由调用方显式指定检验单号时，不受水位限制（补推/排障用）。
/// </para>
/// </remarks>
public class ResultPushService
{
    #region 字段
    private readonly IResultSink _sink;
    private readonly ResultPushOptions _options;
    #endregion

    #region 构造
    /// <summary>实例化检验结果回推服务。</summary>
    /// <param name="sink">结果出口。</param>
    /// <param name="options">回推配置。</param>
    public ResultPushService(IResultSink sink, ResultPushOptions options)
    {
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }
    #endregion

    #region 结果
    /// <summary>检验结果回推结果。</summary>
    public class PushResult
    {
        /// <summary>本次回推是否成功（false 表示未推送或上游拒绝）。</summary>
        public Boolean Success { get; set; }

        /// <summary>出口名称。</summary>
        public String Sink { get; set; }

        /// <summary>本次实际使用的时间起点（按单号补推时为空）。</summary>
        public DateTime? Since { get; set; }

        /// <summary>本次结束后写入的水位（成功后才有值）。</summary>
        public DateTime? LastPushTime { get; set; }

        /// <summary>命中的检验单数。</summary>
        public Int32 Matched { get; set; }

        /// <summary>成功推送的检验单数。</summary>
        public Int32 Pushed { get; set; }

        /// <summary>推送的检验单号。</summary>
        public IList<String> OrderNos { get; set; } = new List<String>();

        /// <summary>耗时（毫秒）。</summary>
        public Int64 ElapsedMs { get; set; }

        /// <summary>结果说明。</summary>
        public String Message { get; set; }
    }
    #endregion

    #region 推送
    /// <summary>执行一次检验结果回推。</summary>
    /// <param name="orderNo">指定检验单号（补推单张）；为空则按水位增量推送。</param>
    /// <param name="since">显式指定增量起点（补推历史）；为空时按水位推算。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>回推结果。</returns>
    public async Task<PushResult> PushAsync(String orderNo = null, DateTime? since = null, CancellationToken cancellationToken = default)
    {
        var result = new PushResult { Sink = _sink.Name };

        if (!_options.IsConfigured)
        {
            result.Message = $"未配置上游地址（{ResultPushOptions.SectionName}:BaseUrl），无法回推检验结果";
            return result;
        }

        var startedAt = DateTime.Now;
        IList<InspectionOrder> orders;
        if (!String.IsNullOrWhiteSpace(orderNo))
        {
            var one = InspectionOrder.FindByOrderNo(orderNo.Trim());
            if (one == null)
            {
                result.Message = $"检验单 {orderNo} 不存在";
                return result;
            }
            if (one.Status != "Review" && one.Status != "Completed")
            {
                result.Message = $"检验单 {one.OrderNo} 当前状态为 {one.Status}，尚未判定完成，无需回推";
                return result;
            }

            orders = new List<InspectionOrder> { one };
        }
        else
        {
            var from = since ?? ResolveSince(startedAt);
            result.Since = from;

            var exp = new WhereExpression();
            exp &= (InspectionOrder._.Status == "Review") | (InspectionOrder._.Status == "Completed");
            exp &= InspectionOrder._.UpdateTime > from;
            orders = InspectionOrder.FindAll(exp);
        }

        result.Matched = orders.Count;
        if (orders.Count == 0)
        {
            result.Success = true;
            result.Message = result.Since.HasValue
                ? $"自 {result.Since:yyyy-MM-dd HH:mm} 起没有需要回推的检验单"
                : "没有需要回推的检验单";
            IntegrationState.Set(IntegrationState.ResultLastSummaryKey, result.Message);
            return result;
        }

        var batchSize = _options.BatchSize > 0 ? _options.BatchSize : 50;
        try
        {
            foreach (var batch in Chunk(orders, batchSize))
            {
                cancellationToken.ThrowIfCancellationRequested();

                await _sink.PushAsync(batch.Select(ToItem).ToList(), cancellationToken).ConfigureAwait(false);
                result.Pushed += batch.Count;
                foreach (var order in batch) result.OrderNos.Add(order.OrderNo);
            }

            result.Success = true;
            result.LastPushTime = startedAt;
            IntegrationState.SetTime(IntegrationState.ResultLastPushKey, startedAt);
            result.Message = $"回推 {result.Pushed} 张检验单结果成功";
        }
        catch (OperationCanceledException)
        {
            result.Message = "回推已取消";
            result.ElapsedMs = (Int64)(DateTime.Now - startedAt).TotalMilliseconds;
            IntegrationState.Set(IntegrationState.ResultLastSummaryKey, result.Message);
            throw;
        }
        catch (Exception ex)
        {
            // 上游失败不推进水位：已成功的批次下次会被重推，要求上游按检验单号幂等覆盖
            result.Success = false;
            result.Message = ex.Message;
        }

        result.ElapsedMs = (Int64)(DateTime.Now - startedAt).TotalMilliseconds;
        if (result.Success) result.Message = BuildMessage(result);

        IntegrationState.Set(IntegrationState.ResultLastSummaryKey, result.Message);
        return result;
    }

    /// <summary>推算增量起点：上次水位回退重叠窗口，首次回溯配置天数。</summary>
    private DateTime ResolveSince(DateTime now)
    {
        var last = IntegrationState.GetTime(IntegrationState.ResultLastPushKey);
        if (last != null) return last.Value.AddMinutes(-Math.Max(0, _options.OverlapMinutes));

        var days = _options.InitialSinceDays > 0 ? _options.InitialSinceDays : 7;
        return now.AddDays(-days);
    }

    /// <summary>实体 → 回推契约。</summary>
    private static InspectionResultSyncItem ToItem(InspectionOrder o) => new()
    {
        OrderNo = o.OrderNo,
        RCNumber = o.RCNumber,
        RCLineNo = o.RCLineNo,
        PONumber = o.PONumber,
        POLineNo = o.POLineNo,
        SequenceNo = o.SequenceNo,
        InspectCount = o.InspectCount,
        ItemCode = o.ItemCode,
        SupplierCode = o.SupplierCode,
        Status = o.Status,
        Disposition = o.Disposition,
        DispositionApprover = o.DispositionApprover,
        DispositionDate = o.DispositionDate,
        SubmitTime = o.SubmitTime,
        CreateTime = o.CreateTime
    };

    /// <summary>按固定大小切批。</summary>
    private static IEnumerable<IList<InspectionOrder>> Chunk(IList<InspectionOrder> source, Int32 size)
    {
        for (var i = 0; i < source.Count; i += size)
        {
            yield return source.Skip(i).Take(size).ToList();
        }
    }

    /// <summary>拼装结果说明。</summary>
    private static String BuildMessage(PushResult result)
    {
        var sb = new StringBuilder();
        sb.Append($"回推 {result.Pushed} 张检验单结果成功");
        if (result.Since.HasValue) sb.Append($"（增量起点 {result.Since:yyyy-MM-dd HH:mm}）");

        return sb.ToString();
    }
    #endregion
}
