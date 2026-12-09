using System;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 2026-12-09 第二轮分页巡检：供应商联系人页左侧供应商列表、尺寸规格统计。
/// </summary>
/// <remarks>
/// 守的是「后端不整表返回」这条底线：供应商列表真分页（总数/当页/越界页），
/// 联系人统计只查当前页编码，尺寸规格的两个总数走 SQL Count、缺口对照走过滤查询。
/// </remarks>
public class ListPagingAndStatsTests
{
    /// <summary>造若干供应商（编码补零，字符串序即业务序）。</summary>
    private static void SeedSuppliers(Int32 count)
    {
        for (var i = 1; i <= count; i++)
            new Supplier { SupplierCode = $"S-{i:D3}", Name = $"供应商{i:D3}", Enable = true }.Insert();
    }

    [Fact(DisplayName = "供应商分页：只回当页，总数是全量，越界页为空")]
    public void Supplier_SearchPaged_ReturnsSinglePage()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedSuppliers(120);
            // 空编码不是可选供应商，不能混进左侧列表
            new Supplier { SupplierCode = "", Name = "空编码", Enable = true }.Insert();

            var p1 = Supplier.Finder.SearchPaged(null, 1, 50, out var total1);
            var p2 = Supplier.Finder.SearchPaged(null, 2, 50, out var total2);
            var p3 = Supplier.Finder.SearchPaged(null, 3, 50, out var total3);

            Assert.Equal(120, total1);
            Assert.Equal(120, total2);
            Assert.Equal(50, p1.Count);
            Assert.Equal(50, p2.Count);
            Assert.Equal(20, p3.Count);
            Assert.Equal("S-001", p1[0].SupplierCode);
            Assert.Equal("S-051", p2[0].SupplierCode);
            Assert.Equal("S-101", p3[0].SupplierCode);

            var beyond = Supplier.Finder.SearchPaged(null, 9, 50, out var totalBeyond);
            Assert.Empty(beyond);
            Assert.Equal(120, totalBeyond);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "供应商分页：关键字按编码 / 名称模糊，总数随过滤重算")]
    public void Supplier_SearchPaged_FiltersByKeyword()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new Supplier { SupplierCode = "AA-100", Name = "上海电机", Enable = true }.Insert();
            new Supplier { SupplierCode = "BB-200", Name = "苏州电机", Enable = true }.Insert();
            new Supplier { SupplierCode = "CC-300", Name = "塑胶件", Enable = true }.Insert();

            var byCode = Supplier.Finder.SearchPaged("aa-", 1, 50, out var totalCode);
            Assert.Equal(1, totalCode);
            Assert.Equal("AA-100", byCode[0].SupplierCode);

            var byName = Supplier.Finder.SearchPaged("电机", 1, 50, out var totalName);
            Assert.Equal(2, totalName);
            Assert.All(byName, e => Assert.EndsWith("电机", e.Name));

            var none = Supplier.Finder.SearchPaged("不存在", 1, 50, out var totalNone);
            Assert.Equal(0, totalNone);
            Assert.Empty(none);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "联系人统计：只统计当前页供应商，不扫整张联系人表")]
    public void SupplierStats_OnlyCountsCurrentPage()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var service = new SupplierContactService();
            new SupplierContact { SupplierCode = "S-1", ContactName = "甲", Email = "a@x.com", IsPrimary = true, Enable = true }.Insert();
            new SupplierContact { SupplierCode = "S-2", ContactName = "乙", Email = "b@x.com", IsPrimary = true, Enable = true }.Insert();

            var stats = service.GetStats(["S-1"]);
            Assert.Single(stats);
            Assert.Equal(1, stats["S-1"].Total);
            Assert.True(stats["S-1"].HasUsablePrimary);

            Assert.Empty(service.GetStats([]));
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "尺寸规格统计：两个总数走 SQL Count，缺口只对照已分类且有模板的启用料号")]
    public void DimensionStats_UsesFilteredQueries()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var plan = new InspectPlan
            {
                PlanCode = "PD-STATS", Category = InspectPlan.CategoryDimension,
                Version = 1, Status = InspectPlan.StatusPublished, Enable = true
            };
            plan.Insert();

            var category = new ItemCategory { Name = "尺寸分类", DefaultDimensionPlanId = plan.Id, Enable = true };
            category.Insert();

            // 该模板只有 1 个适用测量项：停用项、外观项和未指派项都不算
            new InspectPlanLine { PlanId = plan.Id, InspectItemCode = "D-1", Category = InspectPlan.CategoryDimension, IsApplicable = true, Enable = true }.Insert();
            new InspectPlanLine { PlanId = plan.Id, InspectItemCode = "D-2", Category = InspectPlan.CategoryDimension, IsApplicable = false, Enable = true }.Insert();
            new InspectPlanLine { PlanId = plan.Id, InspectItemCode = "V-1", Category = InspectPlan.CategoryVisual, IsApplicable = true, Enable = true }.Insert();

            new ItemMaster { ItemCode = "I-1", ItemName = "缺规格", CategoryId = category.Id, Enable = true }.Insert(); // 走分类默认，缺规格
            new ItemMaster { ItemCode = "I-2", ItemName = "规格齐全", CategoryId = category.Id, DefaultDimensionPlanId = plan.Id, Enable = true }.Insert(); // 料号例外
            new ItemMaster { ItemCode = "I-3", ItemName = "停用", CategoryId = category.Id, Enable = false }.Insert(); // 停用不参与
            new ItemMaster { ItemCode = "I-4", ItemName = "未分类", CategoryId = 0, Enable = true }.Insert(); // 未分类不参与缺口

            new ItemDimensionSpec { ItemCode = "I-2", InspectItemCode = "D-1", Enable = true }.Insert();
            new ItemDimensionSpec { ItemCode = "I-2", InspectItemCode = "D-2", Enable = false }.Insert(); // 停用规格不算

            Assert.Equal(3, ItemMaster.Finder.CountEnabled());
            Assert.Equal(2, ItemMaster.Finder.CountEnabledWithCategory());

            var candidates = ItemMaster.Finder.FindDimensionCandidates([category.Id]);
            Assert.Equal(2, candidates.Count);
            Assert.All(candidates, e => Assert.True(e.CategoryId > 0));

            var applicable = InspectPlanLine.Finder.CountApplicableDimensionByPlans([plan.Id]);
            Assert.Equal(1, applicable[plan.Id]);

            var specs = ItemDimensionSpec.Finder.CountEnabledByItemCodes(candidates.Select(e => e.ItemCode).ToList());
            Assert.Equal(1, specs["I-2"]);
            Assert.False(specs.ContainsKey("I-1"));

            var incomplete = candidates.Count(item =>
            {
                var id = item.DefaultDimensionPlanId > 0 ? item.DefaultDimensionPlanId : plan.Id;
                applicable.TryGetValue(id, out var need);
                specs.TryGetValue(item.ItemCode, out var have);
                return need > have;
            });
            Assert.Equal(1, incomplete);
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
