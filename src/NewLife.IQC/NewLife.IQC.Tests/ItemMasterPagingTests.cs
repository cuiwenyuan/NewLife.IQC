using System;
using System.Linq;
using System.Reflection;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Areas.Basics.Controllers;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 料号列表的服务端分页（2026-12-09 线上反馈「几千条一起加载，页面无响应」）。
/// </summary>
/// <remarks>
/// <para>守的是三件事：<b>真·分页</b>（只回当页、总数正确）、<b>关键字与筛选下沉到 SQL</b>、
/// <b>页大小钳制</b>（前端传多大都不许把整表拖回来）。</para>
/// <para>只测数据层与参数归一，不起宿主：页面的分页器行为属于前端，由前端基线覆盖。</para>
/// </remarks>
public class ItemMasterPagingTests
{
    /// <summary>造 <paramref name="count"/> 个料号（料号 M-001 起，零填充保证字符串序即业务序）。</summary>
    private static void SeedItems(Int32 count)
    {
        for (var i = 1; i <= count; i++)
        {
            new ItemMaster { ItemCode = $"M-{i:D3}", ItemName = $"物料{i:D3}", Enable = true }.Insert();
        }
    }

    [Fact(DisplayName = "料号分页：只回当页，总数是全量，按料号升序且页间不重叠")]
    public void SearchPaged_ReturnsSinglePageWithTotal()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItems(120);

            var page1 = ItemMaster.Finder.SearchPaged(null, false, false, 0, 1, 50, out var total1);
            var page2 = ItemMaster.Finder.SearchPaged(null, false, false, 0, 2, 50, out var total2);
            var page3 = ItemMaster.Finder.SearchPaged(null, false, false, 0, 3, 50, out var total3);

            Assert.Equal(120, total1);
            Assert.Equal(120, total2);
            Assert.Equal(50, page1.Count);
            Assert.Equal(50, page2.Count);
            Assert.Equal(20, page3.Count);
            Assert.Equal("M-001", page1[0].ItemCode);
            Assert.Equal("M-051", page2[0].ItemCode);
            Assert.Equal("M-101", page3[0].ItemCode);

            // 越界页返回空集合，但总数照旧——前端据此把页码拉回最后一页
            var beyond = ItemMaster.Finder.SearchPaged(null, false, false, 0, 9, 50, out var totalBeyond);
            Assert.Empty(beyond);
            Assert.Equal(120, totalBeyond);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "料号分页：关键字按 料号 / 名称 / 分类名 模糊，总数据过滤后重算")]
    public void SearchPaged_FiltersByKeyword()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new ItemMaster { ItemCode = "A-100", ItemName = "直流电机", CategoryName = "电机类", Enable = true }.Insert();
            new ItemMaster { ItemCode = "A-200", ItemName = "交流电机", CategoryName = "电机类", Enable = true }.Insert();
            new ItemMaster { ItemCode = "B-300", ItemName = "塑胶外壳", CategoryName = "结构件", Enable = true }.Insert();
            new ItemMaster { ItemCode = "B-400", ItemName = "五金弹片", CategoryName = "结构件", Enable = true }.Insert();

            // 料号命中
            var byCode = ItemMaster.Finder.SearchPaged("A-1", false, false, 0, 1, 50, out var totalCode);
            Assert.Equal(1, totalCode);
            Assert.Equal("A-100", byCode[0].ItemCode);

            // 名称命中：两个电机
            var byName = ItemMaster.Finder.SearchPaged("电机", false, false, 0, 1, 50, out var totalName);
            Assert.Equal(2, totalName);
            Assert.All(byName, e => Assert.EndsWith("电机", e.ItemName));

            // 分类名命中：结构件两个
            var byCategory = ItemMaster.Finder.SearchPaged("结构件", false, false, 0, 1, 50, out var totalCategory);
            Assert.Equal(2, totalCategory);
            Assert.All(byCategory, e => Assert.Equal("结构件", e.CategoryName));

            // 无命中时总数为 0 且不返回半截数据
            var none = ItemMaster.Finder.SearchPaged("不存在的关键字", false, false, 0, 1, 50, out var totalNone);
            Assert.Equal(0, totalNone);
            Assert.Empty(none);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "料号分页：未分类 / 缺外观两个筛选与全局计数一致")]
    public void SearchPaged_OnlyUncategorizedAndMissingVisual()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = new InspectPlan { PlanCode = "P-V", Version = 1, Status = "Published", Enable = true };
            plan.Insert();

            new ItemMaster { ItemCode = "C-001", ItemName = "未分类缺外观", CategoryId = 0, DefaultVisualPlanId = 0, Enable = true }.Insert();
            new ItemMaster { ItemCode = "C-002", ItemName = "未分类有外观", CategoryId = 0, DefaultVisualPlanId = plan.Id, Enable = true }.Insert();
            new ItemMaster { ItemCode = "C-003", ItemName = "已分类缺外观", CategoryId = 7, DefaultVisualPlanId = 0, Enable = true }.Insert();

            var uncategorized = ItemMaster.Finder.SearchPaged(null, true, false, 0, 1, 50, out var totalUncategorized);
            Assert.Equal(2, totalUncategorized);
            Assert.All(uncategorized, e => Assert.True(e.CategoryId <= 0));

            var missingVisual = ItemMaster.Finder.SearchPaged(null, false, true, 0, 1, 50, out var totalMissing);
            Assert.Equal(2, totalMissing);
            Assert.All(missingVisual, e => Assert.True(e.DefaultVisualPlanId <= 0));

            // 两个筛选可叠加：只有 C-001 同时满足
            var both = ItemMaster.Finder.SearchPaged(null, true, true, 0, 1, 50, out var totalBoth);
            Assert.Equal(1, totalBoth);
            Assert.Equal("C-001", both[0].ItemCode);

            // 角标口径必须与筛选结果同源，否则按钮上的数字会骗人
            Assert.Equal(totalUncategorized, ItemMaster.Finder.CountUncategorized());
            Assert.Equal(totalMissing, ItemMaster.Finder.CountMissingVisual());
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "分页参数归一：页码 <1 归 1，页大小缺省 50、上限 200")]
    public void NormalizePaging_ClampsPageSize()
    {
        var method = typeof(IqcOpsController)
            .GetMethod("NormalizePaging", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(method);

        // 前端传 pageSize=100000（或漏传）都不许把整表拖回来
        var args = new Object[] { 0, 100000 };
        method!.Invoke(null, args);
        Assert.Equal(1, args[0]);
        Assert.Equal(IqcOpsController.MaxPageSize, args[1]);

        args = new Object[] { 3, 0 };
        method.Invoke(null, args);
        Assert.Equal(3, args[0]);
        Assert.Equal(IqcOpsController.DefaultPageSize, args[1]);

        args = new Object[] { 2, 100 };
        method.Invoke(null, args);
        Assert.Equal(2, args[0]);
        Assert.Equal(100, args[1]);
    }
}
