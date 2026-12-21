using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 统计分析服务测试（SQLite）：总体指标、时间趋势补零、供应商/物料排行口径。
/// </summary>
/// <remarks>口径见 <see cref="StatisticsService"/>：只统计已出结论批次，特采计入不合格但单列，按创建时间归期。</remarks>
public class StatisticsServiceTests
{
    #region 夹具
    /// <summary>造一张已出结论的检验单（同一 RC 行只能有一张单，故 RC 号按序号生成）。</summary>
    private static InspectionOrder SeedOrder(Int32 seq, DateTime createTime, String disposition,
        String supplierCode = "S001", String itemCode = "M001", String status = "Completed", Int32 inspectCount = 0)
    {
        var order = new InspectionOrder
        {
            OrderNo = $"IQC-T-{seq:D3}",
            RCNumber = $"RC-T-{seq:D3}",
            RCLineNo = 1,
            InspectCount = inspectCount,
            ItemCode = itemCode,
            SupplierCode = supplierCode,
            Status = status,
            Disposition = disposition,
            CreateTime = createTime
        };
        order.Insert();
        return order;
    }
    #endregion

    [Fact(DisplayName = "统计：总体指标只含已出结论批次，特采计入不合格率并单列")]
    public void Summary_CountsOnlyJudged()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 10, 9, 0, 0);
            SeedOrder(1, day, "Accept");
            SeedOrder(2, day, "Accept");
            SeedOrder(3, day, "Accept");
            SeedOrder(4, day, "Reject");
            SeedOrder(5, day, "Concession");
            // 未出结论的单：进 Total，但不进分母
            SeedOrder(6, day, "Pending", status: "Pending");
            SeedOrder(7, day, "Pending", status: "InProgress");
            // 作废单连 Total 都不算
            SeedOrder(8, day, "Accept", status: "Voided");

            var result = new StatisticsService().GetOverview(day, day, "day");

            Assert.Equal(7, result.Summary.Total);      // 8 张里排除 1 张作废
            Assert.Equal(5, result.Summary.Judged);     // 3 接受 + 1 拒收 + 1 特采
            Assert.Equal(3, result.Summary.Accept);
            Assert.Equal(1, result.Summary.Reject);
            Assert.Equal(1, result.Summary.Concession);
            Assert.Equal(0.6, result.Summary.AcceptRate);
            Assert.Equal(0.4, result.Summary.RejectRate);   // (拒收 + 特采) / 分母
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "统计：日趋势按天补零，折线不断档")]
    public void Trend_FillsEmptyDays()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day1 = new DateTime(2026, 11, 10, 9, 0, 0);
            var day3 = new DateTime(2026, 11, 12, 9, 0, 0);
            SeedOrder(1, day1, "Accept");
            SeedOrder(2, day1, "Reject");
            SeedOrder(3, day3, "Accept");

            var result = new StatisticsService().GetOverview(day1, day3, "day");

            Assert.Equal(3, result.Trend.Count);
            Assert.Equal("2026-11-10", result.Trend[0].Period);
            Assert.Equal(2, result.Trend[0].Total);
            Assert.Equal(0.5, result.Trend[0].AcceptRate);

            // 11-11 无数据：给 0 而不是缺行
            Assert.Equal("2026-11-11", result.Trend[1].Period);
            Assert.Equal(0, result.Trend[1].Total);
            Assert.Equal(0d, result.Trend[1].AcceptRate);

            Assert.Equal("2026-11-12", result.Trend[2].Period);
            Assert.Equal(1d, result.Trend[2].AcceptRate);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "统计：趋势 Total 含未出结论批次，但合格率分母不含")]
    public void Trend_TotalIncludesUnjudged()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 20, 9, 0, 0);
            SeedOrder(1, day, "Accept");
            SeedOrder(2, day, "Pending", status: "Pending");

            var result = new StatisticsService().GetOverview(day, day, "day");

            Assert.Equal(2, result.Trend[0].Total);
            Assert.Equal(1, result.Trend[0].Accept);
            Assert.Equal(1d, result.Trend[0].AcceptRate);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "统计：周/月聚合把同周的批次归到一个桶（周一起算）")]
    public void Trend_WeekAndMonthBuckets()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 2026-11-16 是周一；11-15 周日属上一周
            SeedOrder(1, new DateTime(2026, 11, 15, 9, 0, 0), "Accept");
            SeedOrder(2, new DateTime(2026, 11, 16, 9, 0, 0), "Accept");
            SeedOrder(3, new DateTime(2026, 11, 18, 9, 0, 0), "Reject");
            SeedOrder(4, new DateTime(2026, 12, 1, 9, 0, 0), "Accept");

            var svc = new StatisticsService();
            var week = svc.GetOverview(new DateTime(2026, 11, 14), new DateTime(2026, 11, 20), "week");
            Assert.Equal(2, week.Trend.Count);                  // 11-09 那周 + 11-16 那周
            Assert.Equal("2026-11-09", week.Trend[0].Period);
            Assert.Equal(1, week.Trend[0].Total);
            Assert.Equal("2026-11-16", week.Trend[1].Period);
            Assert.Equal(2, week.Trend[1].Total);
            Assert.Equal(0.5, week.Trend[1].AcceptRate);

            var month = svc.GetOverview(new DateTime(2026, 11, 1), new DateTime(2026, 12, 31), "month");
            Assert.Equal(2, month.Trend.Count);
            Assert.Equal("2026-11", month.Trend[0].Period);
            Assert.Equal(3, month.Trend[0].Total);
            Assert.Equal("2026-12", month.Trend[1].Period);
            Assert.Equal(1, month.Trend[1].Total);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "统计：供应商/物料排行按批次数倒序，带名称与合格率")]
    public void Rank_GroupsBySupplierAndItem()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new Supplier { SupplierCode = "S-BAD", Name = "不良供应商", Enable = true }.Insert();
            new Supplier { SupplierCode = "S-OK", Name = "优质供应商", Enable = true }.Insert();
            new ItemMaster { ItemCode = "M-A", ItemName = "电机", Enable = true }.Insert();

            var day = new DateTime(2026, 11, 10, 9, 0, 0);
            SeedOrder(1, day, "Reject", supplierCode: "S-BAD");
            SeedOrder(2, day, "Reject", supplierCode: "S-BAD");
            SeedOrder(3, day, "Accept", supplierCode: "S-BAD");
            SeedOrder(4, day, "Accept", supplierCode: "S-OK", itemCode: "M-A");

            var result = new StatisticsService().GetOverview(day, day, "day");

            Assert.Equal(2, result.BySupplier.Count);
            var bad = result.BySupplier[0];
            Assert.Equal("S-BAD", bad.Code);
            Assert.Equal("不良供应商", bad.Name);
            Assert.Equal(3, bad.Total);
            Assert.Equal(0.3333, bad.AcceptRate);
            Assert.Equal(2, bad.Reject);

            var ok = result.BySupplier[1];
            Assert.Equal("S-OK", ok.Code);
            Assert.Equal(1d, ok.AcceptRate);

            // 物料维度：M001 三批（主数据未建，名称为空，页面回退显示编码）、M-A 一批
            Assert.Equal(2, result.ByItem.Count);
            Assert.Equal("M001", result.ByItem[0].Code);
            Assert.Equal(3, result.ByItem[0].Total);
            Assert.Null(result.ByItem[0].Name);

            var item = result.ByItem[1];
            Assert.Equal("M-A", item.Code);
            Assert.Equal("电机", item.Name);
            Assert.Equal(1d, item.AcceptRate);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "统计：区间内无数据时各项为 0，不出现 NaN")]
    public void EmptyRange_ReturnsZeros()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var result = new StatisticsService().GetOverview(new DateTime(2026, 1, 1), new DateTime(2026, 1, 3), "day");

            Assert.Equal(0, result.Summary.Total);
            Assert.Equal(0, result.Summary.Judged);
            Assert.Equal(0d, result.Summary.AcceptRate);
            Assert.Equal(0d, result.Summary.RejectRate);
            Assert.Equal(3, result.Trend.Count);
            Assert.All(result.Trend, e => Assert.Equal(0d, e.AcceptRate));
            Assert.Empty(result.BySupplier);
            Assert.Empty(result.ByItem);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "统计：起止日期写反自动互换，非法维度回落为按天")]
    public void InvalidInputs_AreNormalized()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedOrder(1, new DateTime(2026, 11, 10, 9, 0, 0), "Accept");

            var result = new StatisticsService().GetOverview(new DateTime(2026, 11, 12), new DateTime(2026, 11, 10), "quarter");

            Assert.Equal(new DateTime(2026, 11, 10), result.DateFrom);
            Assert.Equal(new DateTime(2026, 11, 12), result.DateTo);
            Assert.Equal("day", result.Dimension);
            Assert.Equal(3, result.Trend.Count);
            Assert.Equal(1, result.Summary.Accept);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
