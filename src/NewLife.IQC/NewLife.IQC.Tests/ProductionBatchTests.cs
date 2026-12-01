using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Contracts;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Services.Integration;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 生产批号（C-9）测试：ERP 下发 → 收货行 → 检验单抬头 → 查询/追溯。
/// </summary>
/// <remarks>
/// <para>本文件钉死四件事：</para>
/// <para>① 批号随收货行落到检验单抬头（同批到货拆多个 RC 行时才能跨行追溯）；</para>
/// <para>② **不带批号也要能建单**——ERP 侧没升级时不能因为少一个可选字段就断链路；</para>
/// <para>③ 续录时前端没带批号，不能把库里原值抹掉；</para>
/// <para>④ 超长前置拦成 400，不落到数据库截断/500。</para>
/// </remarks>
public class ProductionBatchTests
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

    private static IntegrationController NewIntegrationController()
        => new(new ReceiptSyncService(new EmptyReceiptSource(), new ReceiptSyncOptions()),
            new MasterDataPullService(new EmptySupplierSource(), new EmptyItemMasterSource(), new MasterDataPullOptions()));

    /// <summary>造一张收货单推送内容（一行，可选带生产批号）。</summary>
    private static ReceiptSyncItem MakeReceipt(String rcNumber, String productionBatchNo = null) => new()
    {
        RCNumber = rcNumber,
        PONumber = "PO-BATCH-1",
        SupplierCode = "S-BATCH",
        ReceivedQty = 10,
        ReceiptDate = new DateTime(2026, 11, 22, 9, 0, 0),
        ExternalReceiptId = rcNumber,
        Lines =
        {
            new ReceiptSyncLine
            {
                RCLineNo = 1, PONumber = "PO-BATCH-1", POLineNo = "10", SequenceNo = 1,
                ItemCode = "M001", OrderQty = 10, ReceivedQty = 10,
                ProductionBatchNo = productionBatchNo
            }
        }
    };

    /// <summary>最小可提交 DTO：一个目视项、一件、判不合格。</summary>
    private static InspectionOrderSubmitDto BuildDto(String rcNumber, String productionBatchNo, Int32 rcLineNo = 1) => new()
    {
        ItemCode = "M001",
        RCNumber = rcNumber,
        RCLineNo = rcLineNo,
        ProductionBatchNo = productionBatchNo,
        SampleMode = SamplingService.ModeUnified,
        Items = new List<OrderItemSubmitDto>
        {
            new()
            {
                ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                Pieces = new List<PieceValueDto>
                {
                    new() { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Fail }
                }
            }
        }
    };
    #endregion

    [Fact(DisplayName = "生产批号：ERP 随行下发时落到收货行并带入检验单抬头")]
    public void ReceiptPush_CarriesBatchNoToOrder()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var result = Assert.IsType<OkObjectResult>(NewIntegrationController().Receipts(MakeReceipt("RC-B-001", "L20261122A")).Result);
            var gen = Assert.IsType<ReceiptGenResult>(result.Value);
            Assert.False(gen.IsDuplicate);

            var line = Assert.Single(ReceiptLine.FindAll(ReceiptLine.Col.RCNumber == "RC-B-001"));
            Assert.Equal("L20261122A", line.ProductionBatchNo);

            // 检验单抬头必须有同值快照：追溯按检验单查，不靠反查收货行
            var order = Assert.Single(InspectionOrder.FindAll(InspectionOrder.Col.RCNumber == "RC-B-001"));
            Assert.Equal("L20261122A", order.ProductionBatchNo);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "生产批号：ERP 未下发（老版本契约）时照常建单，批号为空")]
    public void ReceiptPush_WithoutBatchNo_StillCreatesOrder()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var result = Assert.IsType<OkObjectResult>(NewIntegrationController().Receipts(MakeReceipt("RC-B-002")).Result);
            var gen = Assert.IsType<ReceiptGenResult>(result.Value);

            Assert.False(gen.IsDuplicate);
            Assert.Single(gen.OrderNos);

            var order = Assert.Single(InspectionOrder.FindAll(InspectionOrder.Col.RCNumber == "RC-B-002"));
            Assert.True(String.IsNullOrEmpty(order.ProductionBatchNo));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "生产批号：手工录入提交后落库，详情按原值回填")]
    public void Submit_ManualBatchNo_PersistsAndEchoes()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var ctrl = new InspectionOrderController();
            var created = Assert.IsType<OrderSubmitResultDto>(
                Assert.IsType<OkObjectResult>(ctrl.Post(BuildDto("RC-B-003", "  L20261123B  ")).Result).Value);

            var order = InspectionOrder.FindById(created.OrderId);
            Assert.Equal("L20261123B", order.ProductionBatchNo);      // 去空格后落库

            var detail = Assert.IsType<InspectionOrderSubmitDto>(
                Assert.IsType<OkObjectResult>(ctrl.GetById(created.OrderId).Result).Value);
            Assert.Equal("L20261123B", detail.ProductionBatchNo);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "生产批号：超过 50 字符前置拦成 400，不落单")]
    public void Submit_OverlongBatchNo_Returns400()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var ctrl = new InspectionOrderController();
            var bad = Assert.IsType<BadRequestObjectResult>(ctrl.Post(BuildDto("RC-B-004", new String('X', 51))).Result);

            Assert.Equal(400, bad.StatusCode);
            Assert.Empty(InspectionOrder.FindAll(InspectionOrder.Col.RCNumber == "RC-B-004"));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "生产批号：继续检验未带批号时，不抹掉预建单上已有的值")]
    public void Submit_ContinueWithoutBatchNo_KeepsOriginal()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            // 收货单预建单（Pending）带上批号——这是生产上最常见的形态：
            // ERP 下发批号、检验员过几天才来录入，中途可能换人/换浏览器
            Assert.IsType<OkObjectResult>(NewIntegrationController().Receipts(MakeReceipt("RC-B-005", "L-ORIGINAL")).Result);
            var pending = Assert.Single(InspectionOrder.FindAll(InspectionOrder.Col.RCNumber == "RC-B-005"));
            Assert.Equal("L-ORIGINAL", pending.ProductionBatchNo);

            // 继续检验：就地提交该 Pending 单，但前端没回传批号（老缓存/草稿回填缺字段）
            var dto = BuildDto("RC-B-005", null);
            dto.UpdateOrderId = pending.Id;
            Assert.IsType<OkObjectResult>(new InspectionOrderController().Post(dto).Result);

            var order = InspectionOrder.FindById(pending.Id);
            Assert.Equal("L-ORIGINAL", order.ProductionBatchNo);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "生产批号：按批号模糊筛选能跨 RC 行聚合，台账导出口径一致")]
    public void Search_ByBatchNo_GroupsAcrossReceipts()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            // 同一生产批拆成两个 RC 行到货：追溯要能一次查出来
            var ctrl = new InspectionOrderController();
            Assert.IsType<OkObjectResult>(ctrl.Post(BuildDto("RC-B-006", "L20261124C")).Result);
            Assert.IsType<OkObjectResult>(ctrl.Post(BuildDto("RC-B-007", "L20261124C")).Result);
            Assert.IsType<OkObjectResult>(ctrl.Post(BuildDto("RC-B-008", "L20261125D")).Result);

            var page = Assert.IsType<PagedResult<InspectionOrderListItemDto>>(
                Assert.IsType<OkObjectResult>(ctrl.Get(new InspectionOrderQueryDto { ProductionBatchNo = "L20261124" }).Result).Value);

            Assert.Equal(2, page.Total);
            Assert.All(page.Items, e => Assert.Equal("L20261124C", e.ProductionBatchNo));

            // 台账导出用同一套筛选，不能「页面筛出 2 条、导出变成 3 条」
            var list = InspectionOrder.SearchForExport(null, null, null, null, null, null, 100, out var total, "L20261124");
            Assert.Equal(page.Total, total);
            Assert.Equal(page.Items.Select(e => e.Id).OrderBy(e => e), list.Select(e => e.Id).OrderBy(e => e));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
