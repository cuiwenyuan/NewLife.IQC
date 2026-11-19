using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Contracts;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Integration;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 双向对接测试（API-06 收货单拉取 / API-07 结果回推）：水位、幂等、失败隔离与响应解析。
/// </summary>
/// <remarks>
/// 全部走假数据源 / 假出口 / 桩 HttpClient，不依赖外部 ERP。
/// 真实链路（Cube 会话、接口日志、定时任务）由集成环境验证。
/// </remarks>
public class ReceiptSyncTests
{
    #region 测试夹具
    /// <summary>假收货单数据源：按页返回预置数据，忽略水位。</summary>
    private class FakeReceiptSource : IReceiptSource
    {
        public String Name => "Fake";

        public IList<ReceiptSyncPage> Pages { get; } = new List<ReceiptSyncPage>();

        /// <summary>最近一次收到的水位（用于断言 ResolveSince 行为）。</summary>
        public DateTime? LastSince { get; private set; }

        public Task<ReceiptSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
        {
            LastSince = since;
            var page = pageIndex <= Pages.Count ? Pages[pageIndex - 1] : new ReceiptSyncPage();
            return Task.FromResult(page);
        }
    }

    /// <summary>假结果出口：记录每批推送内容，可按需抛错模拟上游故障。</summary>
    private class FakeResultSink : IResultSink
    {
        public String Name => "Fake";

        public IList<IList<InspectionResultSyncItem>> Batches { get; } = new List<IList<InspectionResultSyncItem>>();

        public Exception Throw { get; set; }

        public Task PushAsync(IList<InspectionResultSyncItem> items, CancellationToken cancellationToken = default)
        {
            if (Throw != null) throw Throw;

            Batches.Add(items);
            return Task.CompletedTask;
        }
    }

    /// <summary>桩 HTTP 处理器：固定返回一段响应，用于验证解析与错误处理。</summary>
    private class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly String _body;

        public StubHandler(String body, HttpStatusCode status = HttpStatusCode.OK)
        {
            _body = body;
            _status = status;
        }

        public Uri LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(_status) { Content = new StringContent(_body) });
        }
    }

    /// <summary>构造一张只有一行的收货单同步数据（料号默认 M001，须先 SeedPlanWithItems）。</summary>
    private static ReceiptSyncItem MakeItem(String rcNumber, String itemCode = "M001") => new()
    {
        RCNumber = rcNumber,
        PONumber = "PO-SYNC",
        SupplierCode = "S001",
        ReceivedQty = 100,
        ReceiptDate = DateTime.Now,
        ExternalReceiptId = $"EXT-{rcNumber}",
        Lines =
        {
            new ReceiptSyncLine
            {
                RCLineNo = 1,
                PONumber = "PO-SYNC",
                POLineNo = "10",
                SequenceNo = 1,
                ItemCode = itemCode,
                OrderQty = 100,
                ReceivedQty = 100
            }
        }
    };

    /// <summary>插入一张指定状态的检验单，供回推筛选断言。</summary>
    private static InspectionOrder MakeOrder(String orderNo, String rcNumber, String status, String disposition)
    {
        var order = new InspectionOrder
        {
            OrderNo = orderNo,
            RCNumber = rcNumber,
            RCLineNo = 1,
            PONumber = "PO-PUSH",
            POLineNo = "10",
            SequenceNo = 1,
            InspectCount = 1,
            ItemCode = "M001",
            SupplierCode = "S001",
            PlanVersion = 1,
            SampleMode = "Category",
            SampleCountVisual = 5,
            SampleCountDimension = 3,
            SampleCountFunction = 1,
            Status = status,
            Disposition = disposition,
            SubmitTime = DateTime.Now
        };
        order.Insert();

        return order;
    }

    private static ReceiptSyncOptions PullOptions() => new() { BaseUrl = "http://erp.local", PageSize = 50 };

    private static ResultPushOptions PushOptions() => new() { BaseUrl = "http://erp.local" };
    #endregion

    #region 收货单拉取
    [Fact(DisplayName = "拉取同步：新建检验单，重复拉取按收货单号跳过")]
    public async Task Pull_CreatesOrder_ThenSkipsDuplicate()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var source = new FakeReceiptSource();
            source.Pages.Add(new ReceiptSyncPage { Total = 1, Items = { MakeItem("RC-SYNC-001") } });

            var service = new ReceiptSyncService(source, PullOptions());

            var first = await service.SyncAsync();
            Assert.True(first.Success);
            Assert.Equal(1, first.Fetched);
            Assert.Equal(1, first.Created);
            Assert.Equal(0, first.Failed);
            Assert.Single(first.OrderNos);

            // 落库：收货单 + 行 + 待检验单
            var receipt = Receipt.FindByRCNumber("RC-SYNC-001");
            Assert.NotNull(receipt);
            Assert.Equal("Sync", receipt.Source);
            var order = InspectionOrder.FindByRCAndLine("RC-SYNC-001", 1, 1);
            Assert.NotNull(order);
            Assert.Equal("Pending", order.Status);

            // 水位已推进
            Assert.NotNull(IntegrationState.GetTime(IntegrationState.ReceiptLastSyncKey));

            // 再拉一次：同一张单命中已有收货单，跳过而不是报错
            var second = await service.SyncAsync();
            Assert.True(second.Success);
            Assert.Equal(0, second.Created);
            Assert.Equal(1, second.Duplicated);
            Assert.Equal(0, second.Failed);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "拉取同步：单条缺检验方案计入失败，不影响同批其它单据")]
    public async Task Pull_Failure_DoesNotBlockBatch()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var source = new FakeReceiptSource();
            source.Pages.Add(new ReceiptSyncPage
            {
                Total = 2,
                Items = { MakeItem("RC-SYNC-BAD", "NO-PLAN"), MakeItem("RC-SYNC-OK") }
            });

            var result = await new ReceiptSyncService(source, PullOptions()).SyncAsync();

            Assert.True(result.Success);
            Assert.Equal(2, result.Fetched);
            Assert.Equal(1, result.Created);
            Assert.Equal(1, result.Failed);
            var failure = Assert.Single(result.Failures);
            Assert.Equal("RC-SYNC-BAD", failure.Key);
            Assert.Contains("检验方案", failure.Message);

            // 失败单整体回滚，不留半成品收货单
            Assert.Null(Receipt.FindByRCNumber("RC-SYNC-BAD"));
            Assert.NotNull(Receipt.FindByRCNumber("RC-SYNC-OK"));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "拉取同步：未配置上游地址时给出明确提示，不静默返回 0 条")]
    public async Task Pull_NotConfigured_ReturnsHint()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var source = new FakeReceiptSource();
            var result = await new ReceiptSyncService(source, new ReceiptSyncOptions()).SyncAsync();

            Assert.False(result.Success);
            Assert.Contains("BaseUrl", result.Message);
            Assert.Null(source.LastSince);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "拉取解析：兼容 {total,items} 与裸数组两种响应")]
    public async Task RestSource_ParsesBothShapes()
    {
        var objectBody = "{\"total\":1,\"items\":[{\"rcNumber\":\"RC-A\",\"supplierCode\":\"S001\"," +
                         "\"receivedQty\":10,\"lines\":[{\"rcLineNo\":1,\"itemCode\":\"M001\",\"receivedQty\":10}]}]}";
        var objectSource = new RestReceiptSource(
            new HttpClient(new StubHandler(objectBody)), PullOptions());
        var objectPage = await objectSource.PullAsync(DateTime.Now, 1, 50);
        Assert.Equal(1, objectPage.Total);
        var item = Assert.Single(objectPage.Items);
        Assert.Equal("RC-A", item.RCNumber);
        Assert.Equal("M001", Assert.Single(item.Lines).ItemCode);

        var arrayBody = "[{\"RCNumber\":\"RC-B\",\"SupplierCode\":\"S002\",\"Lines\":[{\"RCLineNo\":2,\"ItemCode\":\"M002\"}]}]";
        var arraySource = new RestReceiptSource(
            new HttpClient(new StubHandler(arrayBody)), PullOptions());
        var arrayPage = await arraySource.PullAsync(DateTime.Now, 1, 50);
        Assert.Equal(1, arrayPage.Total);
        Assert.Equal("RC-B", Assert.Single(arrayPage.Items).RCNumber);

        // 非 2xx 必须抛出，让服务层保留水位重试
        var errorSource = new RestReceiptSource(
            new HttpClient(new StubHandler("boom", HttpStatusCode.InternalServerError)), PullOptions());
        var ex = await Assert.ThrowsAsync<IqcBusinessException>(() => errorSource.PullAsync(DateTime.Now, 1, 50));
        Assert.Contains("500", ex.Message);
    }
    #endregion

    #region 结果回推
    [Fact(DisplayName = "结果回推：只推判定/审核状态的单据，成功后才推进水位")]
    public async Task Push_OnlyJudgedOrders_AdvancesWatermark()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            MakeOrder("IQC-PUSH-1", "RC-PUSH-1", "Review", "Accept");
            MakeOrder("IQC-PUSH-2", "RC-PUSH-2", "Completed", "Reject");
            MakeOrder("IQC-PUSH-3", "RC-PUSH-3", "Pending", "Pending");

            var sink = new FakeResultSink();
            var service = new ResultPushService(sink, PushOptions());

            var result = await service.PushAsync();

            Assert.True(result.Success);
            Assert.Equal(2, result.Matched);
            Assert.Equal(2, result.Pushed);
            var batch = Assert.Single(sink.Batches);
            Assert.Equal(2, batch.Count);
            Assert.DoesNotContain(batch, i => i.OrderNo == "IQC-PUSH-3");
            Assert.NotNull(IntegrationState.GetTime(IntegrationState.ResultLastPushKey));

            // 增量：水位已过，再推同一批不再命中。
            // 注意用 OverlapMinutes=0 断言——生产默认回退 10 分钟重叠窗口，
            // 刚推过的单据仍会落在窗口内被重推一次（这是「宁可重推，不可漏单」的代价，上游须按单号幂等）。
            var tight = new ResultPushService(sink, new ResultPushOptions { BaseUrl = "http://erp.local", OverlapMinutes = 0 });
            var again = await tight.PushAsync();
            Assert.True(again.Success);
            Assert.Equal(0, again.Matched);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "结果回推：上游失败不推进水位，下次重推同一批")]
    public async Task Push_UpstreamFailure_KeepsWatermark()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            MakeOrder("IQC-PUSH-F1", "RC-PUSH-F1", "Review", "Accept");

            var sink = new FakeResultSink { Throw = new IqcBusinessException("上游 503") };
            var result = await new ResultPushService(sink, PushOptions()).PushAsync();

            Assert.False(result.Success);
            Assert.Equal(1, result.Matched);
            Assert.Equal(0, result.Pushed);
            Assert.Contains("503", result.Message);
            Assert.Null(IntegrationState.GetTime(IntegrationState.ResultLastPushKey));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "结果回推：指定单号补推，未判定完成的单据不推")]
    public async Task Push_SingleOrder_RespectsStatus()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            MakeOrder("IQC-PUSH-S1", "RC-PUSH-S1", "Review", "Accept");
            MakeOrder("IQC-PUSH-S2", "RC-PUSH-S2", "Pending", "Pending");

            var sink = new FakeResultSink();
            var service = new ResultPushService(sink, PushOptions());

            var ok = await service.PushAsync("IQC-PUSH-S1");
            Assert.True(ok.Success);
            Assert.Equal(1, ok.Pushed);
            Assert.Equal("IQC-PUSH-S1", Assert.Single(Assert.Single(sink.Batches)).OrderNo);

            var rejected = await service.PushAsync("IQC-PUSH-S2");
            Assert.False(rejected.Success);
            Assert.Contains("尚未判定完成", rejected.Message);

            var missing = await service.PushAsync("IQC-NOT-EXIST");
            Assert.False(missing.Success);
            Assert.Contains("不存在", missing.Message);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "结果回推：未配置上游地址时给出明确提示")]
    public async Task Push_NotConfigured_ReturnsHint()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var sink = new FakeResultSink();
            var result = await new ResultPushService(sink, new ResultPushOptions()).PushAsync();

            Assert.False(result.Success);
            Assert.Contains("BaseUrl", result.Message);
            Assert.Empty(sink.Batches);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
    #endregion
}
