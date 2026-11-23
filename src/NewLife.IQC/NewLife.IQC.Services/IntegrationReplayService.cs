using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services;

/// <summary>
/// 接口重放服务：按 <see cref="ApiLog"/> 记录的历史请求重新执行业务逻辑（FR-09-02）。
/// </summary>
/// <remarks>
/// 设计取舍：
/// <list type="bullet">
///   <item><description>**进程内重放，不走 HTTP 回环**。避免自调用带来的 IP 白名单/Token 二次校验问题，
///   也避免占用宿主连接池；业务规则仍由被重放的同一段 Service / Biz 代码保证，不存在第二套实现。</description></item>
///   <item><description>**允许重放已成功的调用**（按用户 2026-11-16 决策）。新日志以 <c>IsReplay=true</c> +
///   <c>SourceLogId</c> 指回原日志，形成可追溯重放链；重复重放同一原单会在链上留下多条记录。</description></item>
///   <item><description>重放前要求入参可用：POST 端点必须有完整 <c>ReplayPayload</c>；GET 端点直接复用 <c>RequestPath</c> 上的查询串。</description></item>
///   <item><description>不重放认证失败（401）请求——认证在授权过滤器阶段短路，不会进入本服务的日志链路，
///   否则未认证请求可被用来放大数据库写入。</description></item>
/// </list>
/// </remarks>
public class IntegrationReplayService
{
    #region 路径常量
    /// <summary>供应商主数据同步路径。</summary>
    public const String PathSuppliers = "/api/integrations/suppliers";

    /// <summary>物料主数据同步路径。</summary>
    public const String PathItemMasters = "/api/integrations/item-masters";

    /// <summary>检验结果查询路径。</summary>
    public const String PathResults = "/api/integrations/results";

    /// <summary>收货单取消路径。</summary>
    public const String PathCancelReceipt = "/api/integrations/receipts/cancel";

    /// <summary>收货单推送路径。</summary>
    public const String PathReceipts = "/api/integrations/receipts";

    /// <summary>请求体/响应体在日志表里的最大留存长度（与 Model.xml 的 2000 对齐）。</summary>
    private const Int32 MaxBodyLength = 2000;

    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };
    #endregion

    #region 结果类型
    /// <summary>重放结果。</summary>
    public class ReplayOutcome
    {
        /// <summary>业务是否成功（不表示接口一定返回 2xx，看 <see cref="StatusCode"/>）。</summary>
        public Boolean Success { get; set; }

        /// <summary>本次重放对应的响应状态码。</summary>
        public Int32 StatusCode { get; set; }

        /// <summary>结果说明。</summary>
        public String Message { get; set; }

        /// <summary>本次重放新写入的日志编号。</summary>
        public Int64 NewLogId { get; set; }
    }
    #endregion

    #region 重放
    /// <summary>按历史日志重放一次调用，并写入新的接口日志。</summary>
    /// <param name="source">原始接口日志。</param>
    /// <param name="operatorName">重放操作人（内部管理员）。</param>
    /// <returns>重放结果。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> 为 null。</exception>
    public ReplayOutcome Replay(ApiLog source, String operatorName)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));

        var path = GetPath(source.RequestPath);
        var watch = Stopwatch.StartNew();

        var outcome = new ReplayOutcome();
        try
        {
            // 非查询类端点依赖入参原文：缺失（历史数据、超限未存）直接判定不可重放，避免退化成"空跑"。
            if (path != PathResults && String.IsNullOrEmpty(source.ReplayPayload))
            {
                outcome = NotReplayable("该日志未保存完整入参（GET 请求或超过留存上限），无法重放");
            }
            else
            {
                switch (path)
                {
                    case PathSuppliers:
                        outcome = ReplaySuppliers(source);
                        break;
                    case PathItemMasters:
                        outcome = ReplayItemMasters(source);
                        break;
                    case PathResults:
                        outcome = ReplayResults(source);
                        break;
                    case PathReceipts:
                        outcome = ReplayReceipts(source);
                        break;
                    case PathCancelReceipt:
                        outcome = ReplayCancelReceipt(source);
                        break;
                    default:
                        outcome.Success = false;
                        outcome.StatusCode = 400;
                        outcome.Message = $"路径 {path} 不支持重放";
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            // 重放失败要落日志并回传原因，不能把异常抛给调用方——否则这次尝试就无从追溯。
            outcome.Success = false;
            outcome.StatusCode = 500;
            outcome.Message = ex.Message;
        }

        watch.Stop();

        var log = new ApiLog
        {
            ApiName = source.ApiName,
            ExternalId = source.ExternalId,
            RequestPath = source.RequestPath,
            HttpMethod = source.HttpMethod,
            AppId = source.AppId,
            // 保留原始调用方 IP，便于对照「原调用」与「内部重放」；重放自身不走网络，没有新的客户端 IP。
            CallerIp = source.CallerIp,
            CallTime = DateTime.Now,
            ElapsedMs = (Int32)watch.ElapsedMilliseconds,
            Result = outcome.Success ? "Success" : "Fail",
            StatusCode = outcome.StatusCode,
            IsReplay = true,
            SourceLogId = source.Id,
            Operator = operatorName,
            RequestBody = Truncate(source.RequestBody),
            ResponseBody = Truncate(outcome.Message),
            ReplayPayload = source.ReplayPayload
        };
        log.Insert();
        outcome.NewLogId = log.Id;

        return outcome;
    }
    #endregion

    #region 各端点重放
    private static ReplayOutcome ReplaySuppliers(ApiLog source)
    {
        var items = Deserialize<List<SupplierSyncItem>>(source);
        if (items == null) return NotReplayable("入参不是合法的供应商同步集合");

        var result = new MasterDataSyncService().SyncSuppliers(items);
        return Ok($"供应商同步完成：新增 {result.Inserted}，更新 {result.Updated}，跳过 {result.Skipped}");
    }

    private static ReplayOutcome ReplayItemMasters(ApiLog source)
    {
        var items = Deserialize<List<ItemMasterSyncItem>>(source);
        if (items == null) return NotReplayable("入参不是合法的物料同步集合");

        var result = new MasterDataSyncService().SyncItemMasters(items);
        return Ok($"物料同步完成：新增 {result.Inserted}，更新 {result.Updated}，跳过 {result.Skipped}");
    }

    private static ReplayOutcome ReplayResults(ApiLog source)
    {
        var query = ParseQuery(source.RequestPath);
        query.TryGetValue("orderNo", out var orderNo);
        query.TryGetValue("rcNumber", out var rcNumber);
        query.TryGetValue("poNumber", out var poNumber);
        query.TryGetValue("poLineNo", out var poLineNo);
        query.TryGetValue("supplierCode", out var supplierCode);
        query.TryGetValue("dateFrom", out var dateFromText);
        query.TryGetValue("dateTo", out var dateToText);

        // 参数缺失/非法时按「未提供」处理：查询类重放不因参数格式失败，只影响命中范围。
        DateTime? dateFrom = DateTime.TryParse(dateFromText, out var df) ? df : null;
        DateTime? dateTo = DateTime.TryParse(dateToText, out var dt) ? dt : null;

        if (String.IsNullOrWhiteSpace(orderNo) && String.IsNullOrWhiteSpace(rcNumber) &&
            String.IsNullOrWhiteSpace(poNumber) && String.IsNullOrWhiteSpace(poLineNo) &&
            String.IsNullOrWhiteSpace(supplierCode) && dateFrom == null && dateTo == null)
            return NotReplayable("原始请求未包含任何查询条件，重放将退化为全表扫描，已拒绝");

        var list = InspectionOrder.SearchForIntegration(orderNo, rcNumber, poNumber, poLineNo, supplierCode,
            dateFrom, dateTo, 1, 200, out var total);

        return Ok($"查询完成：命中 {total} 条，本次返回 {list.Count} 条");
    }

    private static ReplayOutcome ReplayReceipts(ApiLog source)
    {
        var item = Deserialize<ReceiptSyncItem>(source);
        if (item == null || String.IsNullOrWhiteSpace(item.RCNumber))
            return NotReplayable("入参缺少收货单号(RCNumber)");

        var result = new ReceiptService().Import(item);
        if (result.IsDuplicate)
            return Ok($"收货单 {item.RCNumber} 已存在（幂等命中），未新建检验单");

        return Ok($"收货单 {item.RCNumber} 建单完成，生成 {result.Orders.Count} 张检验单");
    }

    private static ReplayOutcome ReplayCancelReceipt(ApiLog source)
    {
        var request = Deserialize<ReceiptCancelRequest>(source);
        if (request == null || String.IsNullOrWhiteSpace(request.RCNumber))
            return NotReplayable("入参缺少收货单号(RCNumber)");

        var result = new ReceiptService().CancelByRCNumber(request.RCNumber);
        if (result == null)
        {
            return new ReplayOutcome
            {
                Success = false,
                StatusCode = 404,
                Message = $"收货单 {request.RCNumber} 不存在"
            };
        }

        return Ok($"收货单 {result.Receipt.RCNumber} 已取消，{result.AffectedOrders} 张检验单置为已作废");
    }
    #endregion

    #region 辅助
    private static ReplayOutcome Ok(String message) => new() { Success = true, StatusCode = 200, Message = message };

    private static ReplayOutcome NotReplayable(String message) => new() { Success = false, StatusCode = 409, Message = message };

    private static T Deserialize<T>(ApiLog source) where T : class
    {
        if (source == null || String.IsNullOrEmpty(source.ReplayPayload)) return null;

        try
        {
            return JsonSerializer.Deserialize<T>(source.ReplayPayload, _jsonOptions);
        }
        catch (JsonException)
        {
            // 入参在记录时是合法 JSON，此处失败通常是手工改过日志表；按不可重放处理。
            return null;
        }
    }

    /// <summary>取请求路径（去掉查询串与末尾斜杠，统一小写比较）。</summary>
    /// <param name="requestPath">日志中的请求路径。</param>
    /// <returns>规范化后的路径。</returns>
    public static String GetPath(String requestPath)
    {
        if (String.IsNullOrWhiteSpace(requestPath)) return String.Empty;

        var path = requestPath;
        var index = path.IndexOf('?');
        if (index >= 0) path = path.Substring(0, index);

        return path.TrimEnd('/').ToLowerInvariant();
    }

    /// <summary>解析查询串为字典（键忽略大小写，值做 URL 解码）。</summary>
    /// <param name="requestPath">含查询串的请求路径。</param>
    /// <returns>查询参数字典。</returns>
    public static IDictionary<String, String> ParseQuery(String requestPath)
    {
        var dic = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        if (String.IsNullOrWhiteSpace(requestPath)) return dic;

        var index = requestPath.IndexOf('?');
        if (index < 0 || index == requestPath.Length - 1) return dic;

        foreach (var pair in requestPath.Substring(index + 1).Split('&'))
        {
            if (String.IsNullOrEmpty(pair)) continue;

            var eq = pair.IndexOf('=');
            if (eq < 0)
            {
                dic[Uri.UnescapeDataString(pair)] = String.Empty;
                continue;
            }

            var key = Uri.UnescapeDataString(pair.Substring(0, eq));
            var value = Uri.UnescapeDataString(pair.Substring(eq + 1));
            dic[key] = value;
        }

        return dic;
    }

    /// <summary>截断到日志表字段长度，避免超长写入失败。</summary>
    /// <param name="text">原始文本。</param>
    /// <returns>截断后的文本。</returns>
    public static String Truncate(String text)
    {
        if (String.IsNullOrEmpty(text)) return text;
        if (text.Length <= MaxBodyLength) return text;

        return text.Substring(0, MaxBodyLength - 3) + "...";
    }
    #endregion
}
