using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.SyncAgent.Config;
using NewLife.IQC.Contracts;
using NewLife.IQC.SyncAgent.Erp;
using NewLife.IQC.SyncAgent.Iqc;
using NewLife.IQC.SyncAgent.Sync;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 取数代理（NewLife.IQC.SyncAgent）契约与容错测试。
/// </summary>
/// <remarks>
/// 代理的 DTO 是独立定义的（不引用实体工程），所以「字段名是否与服务端一致」只能靠测试守：
/// 一旦有人改了契约属性名，<see cref="契约字段名_应与服务端接口文档一致"/> 立刻红。
/// 另外覆盖两级失败语义——单据级失败不阻断且推进水位、链路级失败立即终止且不推进水位。
/// </remarks>
public class SyncAgentTests
{
    #region 夹具
    /// <summary>可编排响应的桩处理器：按入队顺序返回，并记录请求用于断言。</summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Queue<(HttpStatusCode Code, String Body)> _queue = new();

        public List<HttpRequestMessage> Requests { get; } = new List<HttpRequestMessage>();
        public List<String> Bodies { get; } = new List<String>();

        public StubHandler Enqueue(HttpStatusCode code, String body = "{}")
        {
            _queue.Enqueue((code, body));
            return this;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Bodies.Add(request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken));

            var (code, body) = _queue.Count > 0 ? _queue.Dequeue() : (HttpStatusCode.OK, "{}");
            return new HttpResponseMessage(code)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
        }
    }

    /// <summary>假 ERP 源：直接返回预置集合，忽略水位。</summary>
    private sealed class FakeErp : IErpSource
    {
        public IList<ReceiptSyncItem> Receipts { get; } = new List<ReceiptSyncItem>();

        /// <summary>最近一次各类取数收到的 since（独立时间范围用例的断言依据）。</summary>
        public DateTime? SupplierSince { get; private set; }
        public DateTime? ItemMasterSince { get; private set; }
        public DateTime? ReceiptSince { get; private set; }

        public Task<IList<SupplierSyncItem>> ReadSuppliersAsync(DateTime since, CancellationToken cancellationToken = default)
        {
            SupplierSince = since;
            return Task.FromResult<IList<SupplierSyncItem>>(new List<SupplierSyncItem>());
        }

        public Task<IList<ItemMasterSyncItem>> ReadItemMastersAsync(DateTime since, CancellationToken cancellationToken = default)
        {
            ItemMasterSince = since;
            return Task.FromResult<IList<ItemMasterSyncItem>>(new List<ItemMasterSyncItem>());
        }

        public Task<IList<ReceiptSyncItem>> ReadReceiptsAsync(DateTime since, CancellationToken cancellationToken = default)
        {
            ReceiptSince = since;
            return Task.FromResult(Receipts);
        }
    }

    private static IqcClient NewClient(StubHandler handler)
        => new("http://iqc.test", "erp", "token-abc", 30, handler);

    private static ReceiptSyncItem NewReceipt(String rc, String itemCode = "ITEM-001")
        => new()
        {
            RCNumber = rc,
            PONumber = "PO-001",
            SupplierCode = "SUP-001",
            ReceiptDate = new DateTime(2026, 11, 19, 10, 0, 0),
            ExternalReceiptId = "EXT-" + rc,
            Source = "Sync",
            Lines =
            {
                new ReceiptSyncLine
                {
                    RCLineNo = 1,
                    PONumber = "PO-001",
                    POLineNo = "10",
                    SequenceNo = 1,
                    ItemCode = itemCode,
                    OrderQty = 100,
                    ReceivedQty = 100,
                },
            },
        };

    private static SyncAgentSetting NewSetting() => new()
    {
        IqcServer = "http://iqc.test",
        AppId = "erp",
        Token = "token-abc",
        EnableSupplier = false,
        EnableItemMaster = false,
        EnableReceipt = true,
    };
    #endregion

    #region 契约快照
    // 契约类型本身已与 IQC 服务端共用同一份定义（NewLife.IQC.Contracts），字段漂移会在编译期暴露，
    // 这里保留快照是为了钉住「报文里的 JSON 名称」——类型统一了，序列化策略仍可能被改动（命名策略、忽略规则等）。
    [Fact(DisplayName = "取数代理_契约字段名_应与服务端接口文档一致")]
    public void 契约字段名_应与服务端接口文档一致()
    {
        var receipt = NewReceipt("RC-1");
        var json = JsonSerializer.Serialize(receipt, IqcClient.JsonOptions);
        using var doc = JsonDocument.Parse(json);

        var headKeys = doc.RootElement.EnumerateObject().Select(e => e.Name).OrderBy(e => e).ToArray();
        Assert.Equal(
            new[] { "externalReceiptId", "lines", "poNumber", "rcNumber", "receiptDate", "receivedQty", "source", "supplierCode" }.OrderBy(e => e).ToArray(),
            headKeys);

        var lineKeys = doc.RootElement.GetProperty("lines")[0].EnumerateObject().Select(e => e.Name).OrderBy(e => e).ToArray();
        Assert.Equal(
            // productionBatchNo 为 C-9 新增的可选字段：取数 SQL 不带该列时值为 null，
            // 但 JsonOptions 不忽略 null，所以仍会出现在报文里（服务端按可空接收，不影响建单）。
            new[] { "itemCode", "orderQty", "poLineNo", "poNumber", "productionBatchNo", "rcLineNo", "receivedQty", "sequenceNo" }.OrderBy(e => e).ToArray(),
            lineKeys);

        // RCLineNo 必须是 rcLineNo：.NET 的 camelCase 策略会把连续大写前缀整体降格，
        // 若有人手工改成 RcLineNo，这里会变成 rcLineNo 仍通过，但服务端是 RCLineNo→rcLineNo，两边一致；
        // 真正防的是改成 LineNo 之类的重命名。
        Assert.Contains("\"rcLineNo\":1", json);
        Assert.DoesNotContain("\"RCNumber\"", json);
    }

    [Fact(DisplayName = "取数代理_宽容日期_应同时接受 T 分隔与空格分隔")]
    public void 宽容日期_应同时接受两种格式()
    {
        var withT = JsonSerializer.Deserialize<DateHolder>("{\"d\":\"2026-11-19T15:14:40\"}", IqcClient.JsonOptions);
        var withSpace = JsonSerializer.Deserialize<DateHolder>("{\"d\":\"2026-11-19 15:14:40\"}", IqcClient.JsonOptions);

        var expected = new DateTime(2026, 11, 19, 15, 14, 40);
        Assert.Equal(expected, withT.D);
        Assert.Equal(expected, withSpace.D);

        // 未赋值的日期在 IQC 响应里是 0001-01-01 00:00:00 而不是 null，必须能原样解析回来
        var empty = JsonSerializer.Deserialize<DateHolder>("{\"d\":\"0001-01-01 00:00:00\"}", IqcClient.JsonOptions);
        Assert.Equal(DateTime.MinValue, empty.D);
    }

    private sealed class DateHolder
    {
        public DateTime D { get; set; }
    }
    #endregion

    #region 请求构造
    [Fact(DisplayName = "取数代理_推送收货单_应带上凭证头与 camelCase 请求体")]
    public async Task 推送收货单_应带上凭证头与camelCase请求体()
    {
        var handler = new StubHandler().Enqueue(HttpStatusCode.OK, "{\"isDuplicate\":false,\"orderNos\":[\"IQC-1\"]}");
        using var client = NewClient(handler);

        var result = await client.PushReceiptAsync(NewReceipt("RC-1"));

        Assert.False(result.IsDuplicate);
        Assert.Equal("IQC-1", Assert.Single(result.OrderNos));

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/api/integrations/receipts", request.RequestUri.AbsolutePath);
        Assert.Equal("erp", Assert.Single(request.Headers.GetValues("X-IQC-AppId")));
        Assert.Equal("token-abc", Assert.Single(request.Headers.GetValues("X-IQC-Token")));
        Assert.Contains("\"rcNumber\":\"RC-1\"", Assert.Single(handler.Bodies));
    }

    [Fact(DisplayName = "取数代理_推送料号_应打到 item-masters 端点")]
    public async Task 推送料号_应打到item_masters端点()
    {
        var handler = new StubHandler().Enqueue(HttpStatusCode.OK, "{\"inserted\":1,\"updated\":0,\"skipped\":0,\"items\":[]}");
        using var client = NewClient(handler);

        var result = await client.PushItemMastersAsync([new ItemMasterSyncItem { ItemCode = "I-1", ItemName = "螺丝" }]);

        Assert.Equal(1, result.Inserted);
        Assert.Equal("/api/integrations/item-masters", Assert.Single(handler.Requests).RequestUri.AbsolutePath);
        Assert.Contains("螺丝", Assert.Single(handler.Bodies)); // 中文不转义，便于接口日志阅读
    }
    #endregion

    #region 失败分级
    [Fact(DisplayName = "取数代理_服务端 400_应抛出数据问题异常且可读原因来自 message")]
    public async Task 服务端400_应抛出数据问题异常()
    {
        var handler = new StubHandler().Enqueue(HttpStatusCode.BadRequest, "{\"code\":400,\"message\":\"料号 I-9 未找到已发布的默认检验方案\"}");
        using var client = NewClient(handler);

        var ex = await Assert.ThrowsAsync<IqcApiException>(() => client.PushReceiptAsync(NewReceipt("RC-2")));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("料号 I-9 未找到已发布的默认检验方案", ex.Message);
        Assert.False(ex.IsChainFailure);
    }

    [Fact(DisplayName = "取数代理_服务端 401_应判为链路级失败")]
    public async Task 服务端401_应判为链路级失败()
    {
        var handler = new StubHandler().Enqueue(HttpStatusCode.Unauthorized, "{\"code\":401,\"message\":\"Token 无效\"}");
        using var client = NewClient(handler);

        var ex = await Assert.ThrowsAsync<IqcApiException>(() => client.PushReceiptAsync(NewReceipt("RC-3")));

        Assert.Equal(401, ex.StatusCode);
        Assert.True(ex.IsChainFailure);
    }

    [Theory(DisplayName = "失败分级：408 超时/429 限流是临时链路故障，不能当单据失败推进水位")]
    [InlineData(408)]
    [InlineData(429)]
    public void 临时链路故障_应判为链路级失败(Int32 statusCode)
    {
        var ex = new IqcApiException(statusCode, "限流或超时");
        Assert.True(ex.IsChainFailure, $"{statusCode} 应判为链路级失败，否则会推进水位导致单据丢失");
    }

    [Theory(DisplayName = "失败分级：400/404 等数据问题仍是单据级失败")]
    [InlineData(400)]
    [InlineData(404)]
    [InlineData(422)]
    public void 数据问题_仍是单据级失败(Int32 statusCode)
    {
        Assert.False(new IqcApiException(statusCode, "数据问题").IsChainFailure);
    }
    #endregion

    #region 编排语义
    [Fact(DisplayName = "取数代理_单据级失败_不阻断后续单据且推进水位")]
    public async Task 单据级失败_不阻断后续单据且推进水位()
    {
        var handler = new StubHandler()
            .Enqueue(HttpStatusCode.OK, "{\"isDuplicate\":false,\"orderNos\":[\"IQC-1\"]}")
            .Enqueue(HttpStatusCode.BadRequest, "{\"code\":400,\"message\":\"缺少检验方案\"}")
            .Enqueue(HttpStatusCode.OK, "{\"isDuplicate\":false,\"orderNos\":[\"IQC-2\"]}")
            .Enqueue(HttpStatusCode.OK, "{\"isDuplicate\":true,\"orderNos\":[]}");

        var erp = new FakeErp();
        erp.Receipts.Add(NewReceipt("RC-OK-1"));
        erp.Receipts.Add(NewReceipt("RC-BAD"));
        erp.Receipts.Add(NewReceipt("RC-OK-2"));
        erp.Receipts.Add(NewReceipt("RC-DUP"));

        var state = new SyncState();
        using var client = NewClient(handler);
        var runner = new ErpSyncRunner(NewSetting(), client, erp, state);

        var summary = await runner.RunOnceAsync();

        // 4 张单都发出去过，1 张数据失败被记录，其余继续
        Assert.Equal(4, handler.Requests.Count);
        Assert.Equal(1, summary.FailedCount);
        Assert.Contains("RC-BAD", Assert.Single(summary.Failures));
        Assert.Equal(3, summary.ReceiptCount);
        Assert.Equal(2, summary.OrderCount); // 幂等命中的单不贡献新检验单

        // 单据级失败也推进水位：卡住只会让后面所有单都进不来
        Assert.True(state.ReceiptLastTime > DateTime.Now.AddMinutes(-1));
    }

    [Fact(DisplayName = "取数代理_链路级失败_应终止本轮且不推进水位")]
    public async Task 链路级失败_应终止本轮且不推进水位()
    {
        var handler = new StubHandler()
            .Enqueue(HttpStatusCode.Unauthorized, "{\"code\":401,\"message\":\"Token 无效\"}")
            .Enqueue(HttpStatusCode.OK, "{\"isDuplicate\":false,\"orderNos\":[\"IQC-1\"]}");

        var erp = new FakeErp();
        erp.Receipts.Add(NewReceipt("RC-1"));
        erp.Receipts.Add(NewReceipt("RC-2"));

        var state = new SyncState();
        using var client = NewClient(handler);
        var runner = new ErpSyncRunner(NewSetting(), client, erp, state);

        await Assert.ThrowsAsync<IqcApiException>(() => runner.RunOnceAsync());

        // 第一单就 401，第二单不应再发；水位不动，修好凭证后下一轮从原位置重来
        Assert.Single(handler.Requests);
        Assert.Equal(DateTime.MinValue, state.ReceiptLastTime);
    }

    [Fact(DisplayName = "取数代理_未配置取数 SQL_应抛出可读异常")]
    public async Task 未配置取数SQL_应抛出可读异常()
    {
        var source = new SqlErpSource(new SyncAgentSetting());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => source.ReadReceiptsAsync(DateTime.Now));

        Assert.Contains("ReceiptSql", ex.Message);
    }

    [Fact(DisplayName = "取数代理_独立回溯天数_覆盖项生效未配置项沿用全局")]
    public async Task 独立回溯天数_覆盖项生效未配置项沿用全局()
    {
        // 首次运行（水位全空）：收货单单独回溯 30 天，供应商/物料未配置 → 沿用全局 7 天
        var setting = NewSetting();
        setting.EnableSupplier = true;
        setting.EnableItemMaster = true;
        setting.ReceiptInitialBackfillDays = 30;

        var erp = new FakeErp();
        var runner = new ErpSyncRunner(setting, NewClient(new StubHandler()), erp, new SyncState());

        await runner.RunOnceAsync();

        AssertCloseDays(erp.ReceiptSince!.Value, 30);
        AssertCloseDays(erp.SupplierSince!.Value, 7);
        AssertCloseDays(erp.ItemMasterSince!.Value, 7);
    }

    [Fact(DisplayName = "取数代理_独立重叠分钟_覆盖项生效未配置项沿用全局")]
    public async Task 独立重叠分钟_覆盖项生效未配置项沿用全局()
    {
        // 水位已存在：供应商重叠 45 分钟（覆盖），收货单/物料未配置 → 沿用全局 10 分钟
        var setting = NewSetting();
        setting.EnableSupplier = true;
        setting.EnableItemMaster = true;
        setting.SupplierOverlapMinutes = 45;

        var state = new SyncState
        {
            SupplierLastTime = DateTime.Now.AddMinutes(-100),
            ItemMasterLastTime = DateTime.Now.AddMinutes(-100),
            ReceiptLastTime = DateTime.Now.AddMinutes(-100),
        };
        var erp = new FakeErp();
        var runner = new ErpSyncRunner(setting, NewClient(new StubHandler()), erp, state);

        await runner.RunOnceAsync();

        AssertCloseMinutes(erp.SupplierSince!.Value, state.SupplierLastTime, 45);
        AssertCloseMinutes(erp.ItemMasterSince!.Value, state.ItemMasterLastTime, 10);
        AssertCloseMinutes(erp.ReceiptSince!.Value, state.ReceiptLastTime, 10);
    }

    /// <summary>since 应约等于「当前时间 - 天数」（容忍 30 秒时钟抖动）。</summary>
    private static void AssertCloseDays(DateTime actual, Int32 days)
        => Assert.True(Math.Abs((actual - DateTime.Now.AddDays(-days)).TotalSeconds) < 30,
            $"回溯天数不符：实际 {actual:yyyy-MM-dd HH:mm:ss}，期望约 {DateTime.Now.AddDays(-days):yyyy-MM-dd HH:mm:ss}");

    /// <summary>since 应约等于「水位 - 分钟数」（容忍 30 秒时钟抖动）。</summary>
    private static void AssertCloseMinutes(DateTime actual, DateTime watermark, Int32 minutes)
        => Assert.True(Math.Abs((actual - watermark.AddMinutes(-minutes)).TotalSeconds) < 30,
            $"重叠分钟不符：实际 {actual:HH:mm:ss}，期望约 {watermark.AddMinutes(-minutes):HH:mm:ss}");
    #endregion
}
