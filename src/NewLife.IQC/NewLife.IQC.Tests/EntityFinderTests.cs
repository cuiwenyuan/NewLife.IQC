using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 实体数据层查询（<c>Finder</c>）测试：钉死从 Services 搬进实体程序集的四条口径。
/// </summary>
/// <remarks>
/// 背景（2026-12-01）：XC0001 要求拼 WhereExpression 只发生在实体程序集内，原先散在 Services 的
/// 组合条件整体搬到 <c>Entities/Queries/EntityQueries.cs</c>。搬运过程最容易出错的不是方法签名，
/// 而是被顺手改掉的边界语义，因此这里直接对 <c>Finder</c> 断言，不依赖上层服务的间接覆盖：
/// <list type="bullet">
/// <item>区间右开：<c>end</c> 当天算在内、次日零点不算（<c>AddDays(1)</c> 被改坏会让统计多算一天）；</item>
/// <item>排除作废：Voided 单不进统计区间；</item>
/// <item>批量 IN 的空集合短路（<c>IN ()</c> 在 SQL Server 上是语法错误）；</item>
/// <item>分页越界返回空、总数不受分页影响。</item>
/// </list>
/// </remarks>
public class EntityFinderTests
{
    #region 夹具
    /// <summary>造一张检验单（同一 RC 行只能有一张单，故 RC 号按序号生成）。</summary>
    private static InspectionOrder SeedOrder(Int32 seq, DateTime createTime,
        String status = "Completed", String disposition = "Accept")
    {
        var order = new InspectionOrder
        {
            OrderNo = $"IQC-F-{seq:D3}",
            RCNumber = $"RC-F-{seq:D3}",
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

    private static IList<InspectOrderItem> SeedOrderItems(InspectionOrder order, params String[] itemNames)
    {
        var list = new List<InspectOrderItem>();
        foreach (var name in itemNames)
        {
            var item = new InspectOrderItem
            {
                OrderId = order.Id,
                InspectItemCode = name,
                ItemName = name,
                Category = "Visual",
                SampleCount = 1,
                ItemResult = "Pass"
            };
            item.Insert();
            list.Add(item);
        }

        return list;
    }
    #endregion

    [Fact(DisplayName = "Finder：区间查询含 end 当天、不含次日零点")]
    public void FindAllInRange_EndIsInclusiveByDay()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var start = new DateTime(2026, 11, 10);
            var end = new DateTime(2026, 11, 12);

            SeedOrder(1, start);                                      // 起点当天 00:00，含
            SeedOrder(2, new DateTime(2026, 11, 11, 23, 59, 59));     // 区间内
            SeedOrder(3, new DateTime(2026, 11, 12, 23, 59, 59));     // end 当天最末，含
            SeedOrder(4, new DateTime(2026, 11, 13));                 // 次日 00:00，不含
            SeedOrder(5, start.AddSeconds(-1));                       // 起点前一秒，不含

            var rows = InspectionOrder.Finder.FindAllInRange(start, end);

            Assert.Equal(3, rows.Count);
            Assert.Equal(new[] { "RC-F-001", "RC-F-002", "RC-F-003" }, rows.Select(e => e.RCNumber).OrderBy(e => e).ToArray());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "Finder：区间查询排除作废单")]
    public void FindAllInRange_ExcludesVoided()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 10, 9, 0, 0);
            SeedOrder(1, day);
            SeedOrder(2, day, status: "Voided");

            var rows = InspectionOrder.Finder.FindAllInRange(day.Date, day.Date);

            Assert.Single(rows);
            Assert.Equal("RC-F-001", rows[0].RCNumber);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "Finder：拒收计数排除作废、按创建时间起算")]
    public void CountRejectedSince_ExcludesVoided()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var monday = new DateTime(2026, 11, 9);
            SeedOrder(1, monday, disposition: "Reject");                          // 计入
            SeedOrder(2, monday.AddDays(2), disposition: "Reject");               // 计入
            SeedOrder(3, monday.AddDays(2), status: "Voided", disposition: "Reject"); // 作废，不计
            SeedOrder(4, monday.AddDays(2), disposition: "Accept");               // 非拒收，不计
            SeedOrder(5, monday.AddDays(-1), disposition: "Reject");              // 上周，不计

            Assert.Equal(2, InspectionOrder.Finder.CountRejectedSince(monday));
            Assert.Equal(4, InspectionOrder.Finder.CountByStatus("Completed"));   // 作废那张不算
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "Finder：批量 IN 命中多单，空集合直接返回空")]
    public void FindAllByOrderIds_HandlesEmptyAndMany()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 10, 9, 0, 0);
            var one = SeedOrder(1, day);
            var two = SeedOrder(2, day);
            SeedOrder(3, day);

            SeedOrderItems(one, "外观", "尺寸");
            SeedOrderItems(two, "外观");

            var hit = InspectOrderItem.Finder.FindAllByOrderIds([one.Id, two.Id]);
            Assert.Equal(3, hit.Count);
            Assert.DoesNotContain(hit, e => e.OrderId != one.Id && e.OrderId != two.Id);

            // 空集合必须短路，不能拼出 `IN ()`
            Assert.Empty(InspectOrderItem.Finder.FindAllByOrderIds([]));
            Assert.Empty(InspectOrderItem.Finder.FindAllByOrderIds(null));
            Assert.Empty(DefectRecord.Finder.FindAllByOrderIds([]));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "Finder：变更日志分页的总数不受分页影响，越界页返回空")]
    public void ChangeLogSearchPaged_TotalIgnoresPaging()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var day = new DateTime(2026, 11, 10, 9, 0, 0);
            for (var i = 1; i <= 5; i++)
            {
                new ChangeLog
                {
                    ObjectType = "InspectionOrder",
                    ObjectId = "1",
                    FieldName = "Status",
                    Operator = "tester",
                    OperateTime = day.AddMinutes(i)
                }.Insert();
            }

            var page1 = ChangeLog.Finder.SearchPaged("InspectionOrder", "1", null, null,
                day.Date, day.Date.AddDays(1), 1, 2, out var total);
            Assert.Equal(5, total);
            Assert.Equal(2, page1.Count);
            Assert.Equal(5L, page1[0].Id);                      // 按 Id 倒序，第一页是最新两条
            var page3 = ChangeLog.Finder.SearchPaged("InspectionOrder", "1", null, null,
                day.Date, day.Date.AddDays(1), 3, 2, out total);
            Assert.Equal(5, total);
            Assert.Single(page3);

            var beyond = ChangeLog.Finder.SearchPaged("InspectionOrder", "1", null, null,
                day.Date, day.Date.AddDays(1), 9, 2, out total);
            Assert.Equal(5, total);
            Assert.Empty(beyond);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "Finder：批量编码查询只命中给定集合，空集合短路")]
    public void FindByCodes_BatchLookup()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new Supplier { SupplierCode = "S-A", Name = "甲供", Enable = true }.Insert();
            new Supplier { SupplierCode = "S-B", Name = "乙供", Enable = true }.Insert();
            new Supplier { SupplierCode = "S-C", Name = "丙供", Enable = true }.Insert();

            new ItemMaster { ItemCode = "M-A", ItemName = "电机", Enable = true }.Insert();
            new ItemMaster { ItemCode = "M-B", ItemName = "轴承", Enable = true }.Insert();

            new Defect { DefectCode = "D-01", DefectName = "划伤", Category = "Visual", Enable = true }.Insert();
            new Defect { DefectCode = "D-02", DefectName = "尺寸超差", Category = "Dimension", Enable = true }.Insert();

            var suppliers = Supplier.Finder.FindByCodes(["S-A", "S-C"]);
            Assert.Equal(2, suppliers.Count);
            Assert.Equal(new[] { "S-A", "S-C" }, suppliers.Select(e => e.SupplierCode).OrderBy(e => e).ToArray());
            Assert.Empty(Supplier.Finder.FindByCodes([]));

            var items = ItemMaster.Finder.FindByCodes(["M-B"]);
            Assert.Single(items);
            Assert.Equal("M-B", items[0].ItemCode);
            Assert.Equal("轴承", items[0].ItemName);
            Assert.Empty(ItemMaster.Finder.FindByCodes([]));

            var defects = Defect.Finder.FindByCodes(["D-02"]);
            Assert.Single(defects);
            Assert.Equal("尺寸超差", defects[0].DefectName);
            Assert.Equal("Dimension", defects[0].Category);
            Assert.Empty(Defect.Finder.FindByCodes([]));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
}
