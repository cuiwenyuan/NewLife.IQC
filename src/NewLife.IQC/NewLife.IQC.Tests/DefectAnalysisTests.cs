using System;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 缺陷分析（P1 C-11）测试：缺陷类型 Pareto、类别分布、关键项不合格 Top N。
/// </summary>
/// <remarks>
/// <para>本文件钉死四个容易改错的口径：</para>
/// <para>① 只统计<b>已出结论</b>批次的缺陷记录（未出结论的单即使录了不合格描述也不进图）；</para>
/// <para>② Pareto 占比分母是<b>已分类</b>记录数，未分类单独计数（否则累计曲线永远到不了 100%）；</para>
/// <para>③ 累计占比按件数降序逐项累加；</para>
/// <para>④ 关键项按<b>批次数去重</b>排序，同批同项多条不重复计批。</para>
/// </remarks>
public class DefectAnalysisTests
{
    #region 夹具
    /// <summary>造一张检验单（同一 RC 行只能一张单，RC 号按序号生成）。</summary>
    private static InspectionOrder SeedOrder(Int32 seq, DateTime createTime, String disposition, String status = "Completed")
    {
        var order = new InspectionOrder
        {
            OrderNo = $"IQC-D-{seq:D3}",
            RCNumber = $"RC-D-{seq:D3}",
            RCLineNo = 1,
            InspectCount = 0,
            ItemCode = "M001",
            SupplierCode = "S001",
            Status = status,
            Disposition = disposition,
            CreateTime = createTime
        };
        order.Insert();
        return order;
    }

    /// <summary>造一条不合格件记录（唯一索引 OrderID+ItemID+PieceNo，故件号必须递增）。</summary>
    private static void SeedDefect(InspectionOrder order, Int32 pieceNo, String defectCode, String description = null)
        => new DefectRecord
        {
            OrderID = order.ID,
            ItemID = 1,
            PieceNo = pieceNo,
            DefectCode = defectCode,
            Description = description
        }.Insert();

    /// <summary>造一条检验单项。</summary>
    private static void SeedItem(InspectionOrder order, String code, String name, Boolean isKeyItem, String result, String basis = null)
        => new InspectOrderItem
        {
            OrderID = order.ID,
            InspectItemCode = code,
            ItemName = name,
            IsKeyItem = isKeyItem,
            ItemResult = result,
            Basis = basis
        }.Insert();
    #endregion

    [Fact(DisplayName = "缺陷分析：只统计已出结论批次的缺陷记录，未出结论/作废单不进图")]
    public void DefectAnalysis_CountsOnlyJudgedOrders()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 20, 9, 0, 0);
            var accepted = SeedOrder(1, day, "Accept");
            var rejected = SeedOrder(2, day, "Reject");
            var pending = SeedOrder(3, day, "Pending", status: "Review");     // 未出结论
            var voided = SeedOrder(4, day, "Accept", status: "Voided");       // 作废

            SeedDefect(accepted, 1, "SCR");
            SeedDefect(accepted, 2, "SCR");
            SeedDefect(rejected, 1, "DIM");
            SeedDefect(pending, 1, "SCR");    // 不计
            SeedDefect(voided, 1, "SCR");     // 不计

            var result = new StatisticsService().GetDefectAnalysis(day, day);

            Assert.Equal(2, result.JudgedOrders);   // 接受 + 拒收
            Assert.Equal(3, result.TotalDefects);   // 2 划伤 + 1 尺寸，另两条不计
            Assert.Equal(0, result.UncodedDefects);
            Assert.Equal(3, result.CodedDefects);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷分析：Pareto 按件数降序，累计占比逐项累加，分母只算已分类")]
    public void DefectAnalysis_ParetoUsesCodedDenominator()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 20, 9, 0, 0);
            var order = SeedOrder(1, day, "Reject");

            SeedDefect(order, 1, "SCR");
            SeedDefect(order, 2, "SCR");
            SeedDefect(order, 3, "SCR");
            SeedDefect(order, 4, "DIM");
            // 只写了文字、没点类型：不能进分母，否则累计永远到不了 100%
            SeedDefect(order, 5, null, "来料表面有油污");
            SeedDefect(order, 6, null, "外箱破损");

            var result = new StatisticsService().GetDefectAnalysis(day, day);

            Assert.Equal(6, result.TotalDefects);
            Assert.Equal(4, result.CodedDefects);
            Assert.Equal(2, result.UncodedDefects);
            Assert.Equal(0.3333, result.UncodedRate);   // 2 / 6，数据质量信号
            Assert.Equal(2, result.DefectKinds);

            Assert.Equal(2, result.ByDefect.Count);
            Assert.Equal("SCR", result.ByDefect[0].DefectCode);
            Assert.Equal(3, result.ByDefect[0].Count);
            Assert.Equal(0.75, result.ByDefect[0].Share);
            Assert.Equal(0.75, result.ByDefect[0].CumulativeShare);

            Assert.Equal("DIM", result.ByDefect[1].DefectCode);
            Assert.Equal(0.25, result.ByDefect[1].Share);
            Assert.Equal(1d, result.ByDefect[1].CumulativeShare);   // 累计收口到 100%
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷分析：字典缺失时回落编码，并按归属类别分桶（缺失归 Unknown）")]
    public void DefectAnalysis_MapsNamesAndCategories()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 20, 9, 0, 0);
            new DefectDict { DefectCode = "SCR", DefectName = "划伤", Category = "Visual", Enable = true }.Insert();
            // DIM 故意不入字典：模拟老数据里的编码在字典被删/改名
            var order = SeedOrder(1, day, "Reject");
            SeedDefect(order, 1, "SCR");
            SeedDefect(order, 2, "SCR");
            SeedDefect(order, 3, "DIM");

            var result = new StatisticsService().GetDefectAnalysis(day, day);

            Assert.Equal("划伤", result.ByDefect[0].DefectName);
            Assert.Equal("Visual", result.ByDefect[0].Category);

            var dim = result.ByDefect.Single(e => e.DefectCode == "DIM");
            Assert.Equal("DIM", dim.DefectName);                        // 回落为编码，不显示空白

            Assert.Equal(2, result.ByCategory.Count);
            Assert.Equal("Visual", result.ByCategory[0].Category);
            Assert.Equal(2, result.ByCategory[0].Count);
            Assert.Equal(StatisticsService.CategoryUnknown, result.ByCategory[1].Category);
            Assert.Equal(1, result.ByCategory[1].Count);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷分析：关键项按涉及批次数降序，非关键项与合格项不计入")]
    public void DefectAnalysis_KeyItemFailsDedupesOrders()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 20, 9, 0, 0);
            var o1 = SeedOrder(1, day, "Reject");
            var o2 = SeedOrder(2, day, "Concession");
            var o3 = SeedOrder(3, day, "Accept");

            // 关键项「耐压」在两张单都不合格（同批同项两条也只算 1 批）
            SeedItem(o1, "E01", "耐压测试", true, InspectionJudger.Fail, "图纸 A-102 第 3 条");
            SeedItem(o1, "E01", "耐压测试", true, InspectionJudger.Fail);
            SeedItem(o2, "E01", "耐压测试", true, InspectionJudger.Fail, "客户规格书 4.2");
            // 关键项「盐雾」只在一张单不合格 → 排第二
            SeedItem(o2, "E02", "盐雾试验", true, InspectionJudger.Fail, "GB/T 2423.17");
            // 非关键项不合格：不进关键项统计
            SeedItem(o1, "V01", "外观", false, InspectionJudger.Fail);
            // 关键项但合格：不计
            SeedItem(o3, "E01", "耐压测试", true, InspectionJudger.Pass);

            var result = new StatisticsService().GetDefectAnalysis(day, day);

            Assert.Equal(2, result.KeyItemFails.Count);

            var first = result.KeyItemFails[0];
            Assert.Equal("E01", first.InspectItemCode);
            Assert.Equal(2, first.FailOrders);      // o1 + o2，去重后 2 批
            Assert.Equal(3, first.FailItems);       // 三条不合格项记录
            Assert.Equal("客户规格书 4.2", first.Basis);   // 取最近一条非空，回溯图纸/条款

            var second = result.KeyItemFails[1];
            Assert.Equal("E02", second.InspectItemCode);
            Assert.Equal(1, second.FailOrders);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷分析：top 只截断列表，类型个数仍给全量")]
    public void DefectAnalysis_TopTruncatesButKeepsKindCount()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 20, 9, 0, 0);
            var order = SeedOrder(1, day, "Reject");
            SeedDefect(order, 1, "A");
            SeedDefect(order, 2, "B");
            SeedDefect(order, 3, "C");

            var result = new StatisticsService().GetDefectAnalysis(day, day, 1);

            Assert.Single(result.ByDefect);
            Assert.Equal(3, result.DefectKinds);    // 页面要显示「共 N 种，展示前 1 种」
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷分析：区间内无已出结论批次时返回空结构，不抛异常")]
    public void DefectAnalysis_EmptyRangeReturnsEmpty()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 20, 9, 0, 0);
            var result = new StatisticsService().GetDefectAnalysis(day, day);

            Assert.Equal(0, result.JudgedOrders);
            Assert.Equal(0, result.TotalDefects);
            Assert.Equal(0d, result.UncodedRate);
            Assert.Empty(result.ByDefect);
            Assert.Empty(result.ByCategory);
            Assert.Empty(result.KeyItemFails);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
