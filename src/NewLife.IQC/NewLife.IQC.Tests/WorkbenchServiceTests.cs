using System;
using System.IO;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>工作台汇总服务测试（SQLite）：状态计数、本周口径、待发送报告差集。</summary>
public class WorkbenchServiceTests
{
    private static InspectionOrder SeedOrder(Int32 seq, String status, String disposition = "Pending",
        DateTime? createTime = null)
    {
        var order = new InspectionOrder
        {
            OrderNo = $"IQC-W-{seq:D3}",
            RCNumber = $"RC-W-{seq:D3}",
            RCLineNo = 1,
            InspectCount = 0,
            ItemCode = "M001",
            SupplierCode = "S001",
            Status = status,
            Disposition = disposition,
            CreateTime = createTime ?? DateTime.Now
        };
        order.Insert();
        return order;
    }

    [Fact(DisplayName = "工作台：按状态分别计数，作废单不混入")]
    public void Summary_CountsByStatus()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedOrder(1, "Pending");
            SeedOrder(2, "Pending");
            SeedOrder(3, "InProgress");
            SeedOrder(4, "Draft");
            SeedOrder(5, "Review", "Accept");
            SeedOrder(6, "Completed", "Accept");
            SeedOrder(7, "Voided", "Accept");

            var sum = new WorkbenchService().GetSummary(DateTime.Now);

            Assert.Equal(2, sum.Pending);
            Assert.Equal(1, sum.InProgress);
            Assert.Equal(1, sum.Draft);
            Assert.Equal(1, sum.Review);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "工作台：本周不合格按周一起算，上周日的不计入")]
    public void WeekReject_StartsMonday()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 2026-11-20 是周五 → 本周从 2026-11-16（周一）开始
            var now = new DateTime(2026, 11, 20, 10, 0, 0);
            SeedOrder(1, "Completed", "Reject", new DateTime(2026, 11, 15, 23, 0, 0));  // 上周日
            SeedOrder(2, "Completed", "Reject", new DateTime(2026, 11, 16, 0, 30, 0));  // 本周一
            SeedOrder(3, "Completed", "Accept", new DateTime(2026, 11, 18, 9, 0, 0));   // 接受不算
            SeedOrder(4, "Voided", "Reject", new DateTime(2026, 11, 18, 9, 0, 0));      // 作废不算

            Assert.Equal(new DateTime(2026, 11, 16), WorkbenchService.StartOfWeek(now));
            Assert.Equal(1, new WorkbenchService().CountWeekReject(now));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "工作台：待发送报告 = 已完成单中从未成功发送的部分")]
    public void UnsentReport_ExcludesSentOrders()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var sent = SeedOrder(1, "Completed", "Accept");
            SeedOrder(2, "Completed", "Accept");
            SeedOrder(3, "Review", "Accept");   // 未完成，不在待发送范围

            // 成功发送记录：只算 Success，Fail 不算已发送
            new SendLog { OrderID = sent.ID, OrderNo = sent.OrderNo, Channel = "Screen", Status = "Success" }.Insert();
            new SendLog { OrderID = 2, OrderNo = "IQC-W-002", Channel = "Screen", Status = "Fail" }.Insert();

            Assert.Equal(1, new WorkbenchService().CountUnsentReport());
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
