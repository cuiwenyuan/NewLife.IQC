using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Contracts;
using NewLife.IQC.Services.Integration;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 外部收货单推送端点测试（API-00 外部凭证版本 <c>POST /api/integrations/receipts</c>）。
/// </summary>
/// <remarks>
/// 认证过滤器（<c>ExternalApiAuth</c>）在管道里执行，直接调用控制器不会触发，因此这里只覆盖
/// 入参校验、建单与幂等；401 与接口日志由集成环境验证。
/// </remarks>
public class IntegrationReceiptApiTests
{
    #region 夹具
    private class EmptyReceiptSource : IReceiptSource
    {
        public String Name => "Empty";

        public Task<ReceiptSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new ReceiptSyncPage());
    }

    private class EmptySupplierSource : ISupplierPullSource
    {
        public String Name => "Empty";

        public Task<SupplierSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new SupplierSyncPage());
    }

    private class EmptyItemMasterSource : IItemMasterPullSource
    {
        public String Name => "Empty";

        public Task<ItemMasterSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new ItemMasterSyncPage());
    }

    private static IntegrationController NewController()
    {
        var options = new MasterDataPullOptions();
        return new IntegrationController(
            new ReceiptSyncService(new EmptyReceiptSource(), new ReceiptSyncOptions()),
            new MasterDataPullService(new EmptySupplierSource(), new EmptyItemMasterSource(), options));
    }

    private static ReceiptSyncItem MakeItem(String rcNumber, String externalId = null) => new()
    {
        RCNumber = rcNumber,
        PONumber = "PO-API-1",
        SupplierCode = "S-API",
        ReceivedQty = 10,
        ReceiptDate = new DateTime(2026, 11, 19, 9, 0, 0),
        ExternalReceiptId = externalId,
        Lines =
        {
            new ReceiptSyncLine
            {
                RCLineNo = 1, PONumber = "PO-API-1", POLineNo = "10",
                SequenceNo = 1, ItemCode = "M001", OrderQty = 10, ReceivedQty = 10,
            }
        }
    };
    #endregion

    [Fact(DisplayName = "外部推送：收货单号为空返回 400")]
    public void Receipts_MissingRc_Returns400()
    {
        var item = MakeItem("RC-API-000");
        item.RCNumber = "  ";

        var result = NewController().Receipts(item).Result;

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(400, bad.StatusCode);
    }

    [Fact(DisplayName = "外部推送：行集合为空返回 400")]
    public void Receipts_NoLines_Returns400()
    {
        var item = MakeItem("RC-API-001");
        item.Lines.Clear();

        var bad = Assert.IsType<BadRequestObjectResult>(NewController().Receipts(item).Result);
        Assert.Equal(400, bad.StatusCode);
    }

    [Fact(DisplayName = "外部推送：建单成功后重复推送命中幂等")]
    public void Receipts_CreatesOrder_ThenDuplicate()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var ctrl = NewController();

            var first = Assert.IsType<OkObjectResult>(ctrl.Receipts(MakeItem("RC-API-002", "EXT-API-002")).Result);
            var r1 = Assert.IsType<ReceiptGenResultDto>(first.Value);
            Assert.False(r1.IsDuplicate);
            Assert.Single(r1.OrderNos);

            // 落库：来源标记为 Api（与拉取模式的 Sync 区分）
            var receipt = Receipt.FindByRCNumber("RC-API-002");
            Assert.NotNull(receipt);
            Assert.Equal("Api", receipt.Source);

            // 同一 ExternalReceiptId 再推一次：不新建、不报错
            var second = Assert.IsType<OkObjectResult>(ctrl.Receipts(MakeItem("RC-API-002", "EXT-API-002")).Result);
            var r2 = Assert.IsType<ReceiptGenResultDto>(second.Value);
            Assert.True(r2.IsDuplicate);
            Assert.Empty(r2.OrderNos);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
