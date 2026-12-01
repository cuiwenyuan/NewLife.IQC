using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>对外结果查询与复检/取消流程测试（FR-09 API-04/05、§4.3）。</summary>
public class IntegrationAndRecheckTests
{
    private static InspectionOrder CreateOrder(String orderNo, String rc, Int32 rcLine, Int32 count = 1, Boolean locked = true)
    {
        var order = new InspectionOrder
        {
            OrderNo = orderNo,
            RCNumber = rc,
            RCLineNo = rcLine,
            PONumber = "PO001",
            POLineNo = "10",
            SequenceNo = 1,
            InspectCount = count,
            ItemCode = "M001",
            SupplierCode = "SUP1",
            Status = locked ? "Completed" : "InProgress",
            Disposition = locked ? "Reject" : "Pending",
            IsLocked = locked,
            CreateUserName = "tester",
            CreateTime = DateTime.Now,
            // XCode 12 不产出可空值类型；未提交时保持默认值即视为未提交
            SubmitTime = locked ? DateTime.Now : default
        };
        order.Insert();
        return order;
    }

    [Fact(DisplayName = "对外结果查询：按 PO 行精确命中")]
    public void SearchForIntegration_ByPoLine_Matches()
    {
        TestDb.NewDb();
        CreateOrder("IQC-A1", "RC1", 1);
        CreateOrder("IQC-A2", "RC2", 1);

        var list = InspectionOrder.SearchForIntegration(null, null, "PO001", "10", null, null, null, 1, 20, out var total);

        Assert.Equal(2, total);
        Assert.All(list, o => Assert.Equal("PO001", o.PONumber));
    }

    [Fact(DisplayName = "对外结果查询：单号精确匹配不误命中相似单号")]
    public void SearchForIntegration_OrderNo_IsExact()
    {
        TestDb.NewDb();
        CreateOrder("IQC-B1", "RC1", 1);
        CreateOrder("IQC-B11", "RC2", 1);

        var list = InspectionOrder.SearchForIntegration("IQC-B1", null, null, null, null, null, null, 1, 20, out var total);

        Assert.Equal(1, total);
        Assert.Equal("IQC-B1", list[0].OrderNo);
    }

    [Fact(DisplayName = "对外结果查询：分页与总数正确")]
    public void SearchForIntegration_Paging_Works()
    {
        TestDb.NewDb();
        for (var i = 1; i <= 5; i++) CreateOrder($"IQC-C{i}", $"RC{i}", 1);

        var page2 = InspectionOrder.SearchForIntegration(null, null, "PO001", null, null, null, null, 2, 2, out var total);

        Assert.Equal(5, total);
        Assert.Equal(2, page2.Count);
    }

    [Fact(DisplayName = "收货单取消：关联检验单全部置为已作废")]
    public void VoidByRCNumber_MarksAllVoided()
    {
        TestDb.NewDb();
        CreateOrder("IQC-D1", "RC9", 1);
        CreateOrder("IQC-D2", "RC9", 2);
        CreateOrder("IQC-D3", "RC10", 1);

        var affected = InspectionOrder.VoidByRCNumber("RC9");

        Assert.Equal(2, affected);
        Assert.All(InspectionOrder.FindAllByRCNumber("RC9"), o =>
        {
            Assert.Equal("Voided", o.Status);
            Assert.True(o.IsLocked);
        });
        Assert.Equal("Completed", InspectionOrder.FindByOrderNo("IQC-D3").Status);
    }

    [Fact(DisplayName = "收货单取消：重复调用不重复计数")]
    public void VoidByRCNumber_IsIdempotent()
    {
        TestDb.NewDb();
        CreateOrder("IQC-E1", "RC11", 1);

        var first = InspectionOrder.VoidByRCNumber("RC11");
        var second = InspectionOrder.VoidByRCNumber("RC11");

        Assert.Equal(1, first);
        Assert.Equal(0, second);
    }

    [Fact(DisplayName = "复检单：生成次数+1、指向原单、逐件网格重置")]
    public void Recheck_CreatesNextCountWithItems()
    {
        TestDb.NewDb();
        TestDb.SeedPlanWithItems();

        var original = CreateOrder("IQC-F1", "RC20", 1, 1);
        new InspectOrderItem
        {
            OrderId = original.Id,
            InspectItemCode = "D001",
            ItemName = "长度",
            Category = "Dimension",
            StdValue = 50m,
            UpperLimit = 50.10m,
            LowerLimit = 49.90m,
            Unit = "mm",
            DecimalPlaces = 2,
            IncludeUpper = true,
            IncludeLower = true,
            Ac = 0,
            SampleCount = 2,
            ItemResult = "Pass",
            OrderNo = 1
        }.Insert();
        var item = InspectOrderItem.FindAllByOrderId(original.Id).Single();
        new InspectRecord { OrderId = original.Id, ItemId = item.Id, PieceNo = 1, ValueType = "数值", MeasureValue = 50.01m, PassFail = "Pass" }.Insert();

        var result = new RecheckService().CreateFromOrder(original.Id);

        Assert.Equal(2, result.Order.InspectCount);
        Assert.Equal("IQC-F1", result.Order.OriginalOrderNo);
        Assert.Equal("RC20", result.Order.RCNumber);
        Assert.Equal(1, result.Order.RCLineNo);
        Assert.False(result.Order.IsLocked);

        var newItems = InspectOrderItem.FindAllByOrderId(result.Order.Id);
        Assert.Single(newItems);
        Assert.Equal("长度", newItems[0].ItemName);
        Assert.Equal(50.10m, newItems[0].UpperLimit);

        // 逐件网格按原抽样数重建，且实测值不复制（保持未录入）
        var newRecords = InspectRecord.FindAllByOrderId(result.Order.Id);
        Assert.Equal(2, newRecords.Count);
        Assert.All(newRecords, r => Assert.Equal(0m, r.MeasureValue));
    }

    [Fact(DisplayName = "复检单：未完成的单拒绝复检")]
    public void Recheck_UnlockedOrder_Rejected()
    {
        TestDb.NewDb();
        var order = CreateOrder("IQC-G1", "RC21", 1, 1, locked: false);

        var ex = Assert.Throws<IqcBusinessException>(() => new RecheckService().CreateFromOrder(order.Id));
        Assert.Contains("无需复检", ex.Message);
    }

    [Fact(DisplayName = "复检单：已作废的单拒绝复检")]
    public void Recheck_VoidedOrder_Rejected()
    {
        TestDb.NewDb();
        var order = CreateOrder("IQC-H1", "RC22", 1, 1);
        order.Status = "Voided";
        order.Update();

        var ex = Assert.Throws<IqcBusinessException>(() => new RecheckService().CreateFromOrder(order.Id));
        Assert.Contains("已作废", ex.Message);
    }

    [Fact(DisplayName = "复检单：同 RC 行已有未完成复检单时端点返回 409，防并行两单")]
    public void Recheck_UnfinishedRecheckExists_ReturnsConflict()
    {
        TestDb.NewDb();
        var original = CreateOrder("IQC-I1", "RC23", 1, 1);

        // 先生成一张复检单：InspectCount=2、未锁定，等于「还没录完的复检」
        var first = new RecheckService().CreateFromOrder(original.Id);
        Assert.Equal(2, first.Order.InspectCount);

        // 再对原单发起复检 → 端点应拦住，而不是生成第三张/第二张并行单
        var result = new InspectionOrderController().Recheck(original.Id).Result;

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var error = Assert.IsType<ApiError>(conflict.Value);
        Assert.Contains(first.Order.OrderNo, error.Message);
        Assert.Contains("未完成", error.Message);

        // 库里同 RC 行仍只有两张单（原单 + 那一张复检单）
        Assert.Equal(2, InspectionOrder.FindAllByRCNumberAndRCLineNo("RC23", 1).Count);
    }
}
