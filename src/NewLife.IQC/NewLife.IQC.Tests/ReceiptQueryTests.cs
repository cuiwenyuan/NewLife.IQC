using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 收货单查询页测试（GET /api/receipt/query）：三条件模糊过滤、经行的料号过滤、
/// 分页、行明细与关联检验单链接字段。
/// </summary>
/// <remarks>
/// 全员只读查询是纯读路径，不涉及方案/抽样编排，直接控制器级验证映射与过滤即可。
/// 种子数据走与 <see cref="ApiControllerTests"/> 相同的直接 Insert 风格。
/// </remarks>
public class ReceiptQueryTests
{
    #region 测试夹具
    /// <summary>建一张收货单（含审计兜底字段，XCode 非空列显式赋值）；Insert 后 Id 已回填。</summary>
    private static Receipt MakeReceipt(String rcNumber, String supplierCode, DateTime? receiptDate = null)
        => new()
        {
            RCNumber = rcNumber,
            PONumber = $"PO-{rcNumber}",
            SupplierCode = supplierCode,
            ReceivedQty = 10,
            ReceiptDate = receiptDate ?? DateTime.Today,
            Status = "Pending",
            ExternalReceiptId = $"EXT-{rcNumber}",
            Source = "Api"
        };

    /// <summary>建一张收货单（Insert）并挂一行收货单行（ReceiptId 取回填的 Id）。</summary>
    private static Receipt MakeReceiptWithLine(String rcNumber, String supplierCode, Int32 lineNo, String itemCode)
    {
        var receipt = MakeReceipt(rcNumber, supplierCode);
        receipt.Insert();
        MakeLine(receipt.Id, rcNumber, lineNo, itemCode);
        return receipt;
    }

    /// <summary>插一行收货单行（receiptId 必须显式传入，自增 Id 在 Insert 后才回填）。</summary>
    private static void MakeLine(Int32 receiptId, String rcNumber, Int32 lineNo, String itemCode)
        => new ReceiptLine
        {
            ReceiptId = receiptId,
            RCNumber = rcNumber,
            RCLineNo = lineNo,
            PONumber = $"PO-{rcNumber}",
            POLineNo = $"{lineNo * 10}",
            SequenceNo = 1,
            ItemCode = itemCode,
            OrderQty = 10,
            ReceivedQty = 10,
            InspectCount = 0
        }.Insert();

    private static PagedResult<ReceiptQueryDto> CallQuery(
        String rcNumber = null, String supplierCode = null, String itemCode = null,
        Int32 pageIndex = 1, Int32 pageSize = 20)
    {
        var ok = Assert.IsType<OkObjectResult>(
            new ReceiptController().Query(rcNumber, supplierCode, itemCode, pageIndex, pageSize).Result);
        return Assert.IsType<PagedResult<ReceiptQueryDto>>(ok.Value);
    }
    #endregion

    [Fact(DisplayName = "查询：收货单号模糊过滤命中，未命中单不出现")]
    public void Query_ByRCNumber_FuzzyMatch()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            MakeReceiptWithLine("RC-QA-001", "S001", 1, "M001");
            MakeReceiptWithLine("RC-QB-002", "S002", 1, "M002");

            var result = CallQuery(rcNumber: "RC-QA");

            Assert.Equal(1, result.Total);
            var receipt = Assert.Single(result.Items);
            Assert.Equal("RC-QA-001", receipt.RCNumber);
            Assert.Equal("S001", receipt.SupplierCode);
            Assert.Single(receipt.Lines);
            Assert.Equal("M001", receipt.Lines[0].ItemCode);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "查询：供应商编码模糊过滤")]
    public void Query_BySupplierCode_FuzzyMatch()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            MakeReceipt("RC-SA-001", "SUP-A").Insert();
            MakeReceipt("RC-SA-002", "SUP-B").Insert();

            var result = CallQuery(supplierCode: "SUP-A");

            Assert.Equal(1, result.Total);
            Assert.Equal("RC-SA-001", Assert.Single(result.Items).RCNumber);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "查询：料号过滤经收货单行生效，无命中行时返回空集")]
    public void Query_ByItemCode_FiltersThroughLines()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            MakeReceiptWithLine("RC-IA-001", "S001", 1, "ITEM-XYZ");
            MakeReceiptWithLine("RC-IA-002", "S002", 1, "ITEM-ABC");

            // 命中一张
            var hit = CallQuery(itemCode: "XYZ");
            Assert.Equal(1, hit.Total);
            Assert.Equal("RC-IA-001", Assert.Single(hit.Items).RCNumber);

            // 全无命中 → 空集而不是报错（Finder 短路分支）
            var none = CallQuery(itemCode: "NOT-EXIST");
            Assert.Equal(0, none.Total);
            Assert.Empty(none.Items);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "查询：无过滤条件返回最近收货单，分页 total/页数据正确")]
    public void Query_NoFilter_Paged()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            for (var i = 1; i <= 3; i++)
            {
                MakeReceipt($"RC-PG-{i:000}", "S001").Insert();
            }

            var page1 = CallQuery(pageIndex: 1, pageSize: 2);
            Assert.Equal(3, page1.Total);
            Assert.Equal(2, page1.Items.Count);
            Assert.Equal(2, page1.TotalPages);

            var page2 = CallQuery(pageIndex: 2, pageSize: 2);
            Assert.Equal(3, page2.Total);
            Assert.Single(page2.Items);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "查询：行已建检验单时返回链接字段（单号/状态/次序），无单行为空列表")]
    public void Query_LineWithOrder_ReturnsInspectionOrderLinks()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            // 有检验单的行：走与 API-00 相同的建单链路
            var receipt = MakeReceipt("RC-LK-100", "S001");
            var line = new ReceiptLine
            {
                RCNumber = "RC-LK-100", RCLineNo = 1, PONumber = "PO-RC-LK-100",
                POLineNo = "10", SequenceNo = 1, ItemCode = "M001",
                OrderQty = 10, ReceivedQty = 10, InspectCount = 0
            };
            var gen = new ReceiptService(10).GenerateFromReceipt(receipt, new List<ReceiptLine> { line });
            Assert.Single(gen.Orders);

            // 无检验单的对照行
            var emptyReceipt = MakeReceipt("RC-LK-200", "S001");
            emptyReceipt.Insert();
            MakeLine(emptyReceipt.Id, "RC-LK-200", 1, "M001");

            var result = CallQuery(supplierCode: "S001", pageSize: 50);
            Assert.Equal(2, result.Total);

            var withOrder = result.Items.Single(r => r.RCNumber == "RC-LK-100");
            var order = Assert.Single(withOrder.Lines[0].InspectionOrders);
            Assert.Equal(gen.Orders[0].Id, order.Id);
            Assert.Equal(gen.Orders[0].OrderNo, order.OrderNo);
            Assert.Equal("Pending", order.Status);
            Assert.Equal(gen.Orders[0].InspectCount, order.InspectCount);
            Assert.False(order.IsLocked);

            var withoutOrder = result.Items.Single(r => r.RCNumber == "RC-LK-200");
            Assert.Empty(withoutOrder.Lines[0].InspectionOrders);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "查询：复检多张单全部返回（同一 RC 行多检验单链接）")]
    public void Query_RecheckOrders_AllLinked()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var rc = MakeReceipt("RC-RECHECK", "S001");
            rc.Insert();
            MakeLine(rc.Id, "RC-RECHECK", 1, "M001");

            // 两张不同检验次序的单，同一 RC 行（复检场景）
            foreach (var count in new[] { 0, 1 })
            {
                new InspectionOrder
                {
                    OrderNo = $"IQC-RECHECK-{count}",
                    RCNumber = "RC-RECHECK",
                    RCLineNo = 1,
                    InspectCount = count,
                    ItemCode = "M001",
                    SupplierCode = "S001",
                    Status = "Completed"
                }.Insert();
            }

            var result = CallQuery(rcNumber: "RC-RECHECK");
            var line = Assert.Single(Assert.Single(result.Items).Lines);
            Assert.Equal(2, line.InspectionOrders.Count);
            // 按创建时间正序 → 首检在前
            Assert.Equal(0, line.InspectionOrders[0].InspectCount);
            Assert.Equal(1, line.InspectionOrders[1].InspectCount);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
