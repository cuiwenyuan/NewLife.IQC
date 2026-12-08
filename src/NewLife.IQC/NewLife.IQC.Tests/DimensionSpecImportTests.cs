using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>料号尺寸规格 Excel 长表导入（Doc/14）：全有或全无、公差换算、幂等 upsert、ChangeLog。</summary>
public class DimensionSpecImportTests
{
    private static DimensionSpecRow Row(String code, String item, String std, String tol,
        String upper = "", String lower = "", String places = "2", String enable = "是")
        => new()
        {
            RowNo = 2, ItemCode = code, InspectItemCode = item, StdValue = std, Tolerance = tol,
            UpperLimit = upper, LowerLimit = lower, Unit = "mm", DecimalPlaces = places,
            IncludeUpper = "是", IncludeLower = "是", Enable = enable
        };

    private static void SeedItemAndDict()
    {
        new ItemMaster { ItemCode = "M-IMP", ItemName = "导入料号", Enable = true }.Insert();
        new InspectItem
        {
            InspectItemCode = "D-IMP", ItemName = "导入测量项", Category = InspectPlan.CategoryDimension, Enable = true
        }.Insert();
        new InspectItem
        {
            InspectItemCode = "D-OTHER", ItemName = "另一测量项", Category = InspectPlan.CategoryDimension, Enable = true
        }.Insert();
    }

    [Fact(DisplayName = "规格导入：对称公差按标准值换算上下限与偏差，落库并留痕")]
    public void Import_AbsoluteTolerance_PersistsAndLogs()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItemAndDict();
            var result = new DimensionSpecImportService().Import([Row("M-IMP", "D-IMP", "50", "±0.1")]);

            Assert.True(result.Success);
            Assert.Equal(1, result.Inserted);
            Assert.Equal(1, result.TotalRows);

            var spec = ItemDimensionSpec.FindByItemCodeAndInspectItemCode("M-IMP", "D-IMP");
            Assert.NotNull(spec);
            Assert.Equal(50m, spec.StdValue);
            Assert.Equal(0.1m, spec.UpperDeviation);
            Assert.Equal(-0.1m, spec.LowerDeviation);
            Assert.Equal(50.1m, spec.UpperLimit);
            Assert.Equal(49.9m, spec.LowerLimit);
            Assert.Equal(2, spec.DecimalPlaces);
            Assert.True(spec.Enable);

            var log = ChangeLog.FindAll(ChangeLog.Col.ObjectType == ChangeLogService.ObjectItemDimensionSpec).Single();
            Assert.Equal("M-IMP|D-IMP", log.ObjectId);
            Assert.Equal("*", log.FieldName);
            Assert.Contains("导入新增", log.NewValue);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Theory(DisplayName = "规格导入：百分比公差按标准值换算（±10% → ±5）")]
    [InlineData("±10%", "50", "5")]
    [InlineData("±5%", "20", "1")]
    public void Tolerance_Percent_ConvertsByStdValue(String tolerance, String std, String expectedDev)
    {
        Assert.True(DimensionSpecImportService.TryTolerance(tolerance, Decimal.Parse(std),
            out var upper, out var lower, out _));
        Assert.Equal(Decimal.Parse(expectedDev), upper);
        Assert.Equal(-Decimal.Parse(expectedDev), lower);
    }

    [Fact(DisplayName = "规格导入：任一行非法则整批不落库，并返回全部错误行")]
    public void Import_AnyBadRow_RollsBackAll()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItemAndDict();
            new ItemMaster { ItemCode = "M-OK", ItemName = "正常料号", Enable = true }.Insert();

            var rows = new List<DimensionSpecRow>
            {
                Row("M-OK", "D-IMP", "10", "±0.1"),
                Row("M-NOT-EXIST", "D-IMP", "20", "±0.2"),
                Row("M-IMP", "D-BAD", "30", "±0.3"),
                Row("M-IMP", "D-IMP", "abc", "±0.4"),
                Row("M-OK", "D-OTHER", "40", "0.1")
            };
            var result = new DimensionSpecImportService().Import(rows);

            Assert.False(result.Success);
            Assert.Equal(4, result.Errors.Count);
            Assert.Equal(0, result.Inserted);
            Assert.Empty(ItemDimensionSpec.FindAll());
            Assert.Contains(result.Errors, e => e.Message.Contains("料号 M-NOT-EXIST 不存在"));
            Assert.Contains(result.Errors, e => e.Message.Contains("不是测量"));
            Assert.Contains(result.Errors, e => e.Message.Contains("标准值"));
            Assert.Contains(result.Errors, e => e.Message.Contains("公差"));
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格导入：重复导入同表按料号+项目覆盖，不产生重复行")]
    public void Import_Idempotent_Upsert()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItemAndDict();
            var service = new DimensionSpecImportService();

            var first = service.Import([Row("M-IMP", "D-IMP", "50", "±0.1")]);
            var second = service.Import([Row("M-IMP", "D-IMP", "60", "±0.2")]);

            Assert.Equal(1, first.Inserted);
            Assert.Equal(1, second.Updated);
            Assert.Equal(0, second.Inserted);
            var all = ItemDimensionSpec.FindAll();
            Assert.Single(all);
            Assert.Equal(60m, all[0].StdValue);
            Assert.Equal(60.2m, all[0].UpperLimit);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格导入：直接上下限支持非对称，且与公差互斥")]
    public void Import_DirectLimits_Asymmetric()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItemAndDict();
            var service = new DimensionSpecImportService();
            var row = Row("M-IMP", "D-IMP", "50", "", "50.3", "49.7");
            var result = service.Import([row]);

            Assert.True(result.Success);
            var spec = ItemDimensionSpec.FindByItemCodeAndInspectItemCode("M-IMP", "D-IMP");
            Assert.Equal(50.3m, spec.UpperLimit);
            Assert.Equal(49.7m, spec.LowerLimit);
            Assert.Equal(0.3m, spec.UpperDeviation);
            Assert.Equal(-0.3m, spec.LowerDeviation);

            var conflict = service.Import([Row("M-IMP", "D-IMP", "50", "±0.1", "50.3", "49.7")]);
            Assert.False(conflict.Success);
            Assert.Contains("只能填一种", conflict.Errors[0].Message);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格导入：导入后建单能取到新规格，不再报缺项")]
    public void Import_ThenResolve_NoMissingSpec()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItemAndDict();
            var plan = new InspectPlan
            {
                PlanCode = "PD-IMP", Category = InspectPlan.CategoryDimension, Version = 1,
                Status = PlanBindingService.StatusPublished, Enable = true
            };
            plan.Insert();
            new InspectPlanLine
            {
                PlanId = plan.Id, InspectItemCode = "D-IMP", Category = InspectPlan.CategoryDimension,
                IsApplicable = true, Ac = 0, StdValue = 0, UpperLimit = 0, LowerLimit = 0
            }.Insert();
            var item = ItemMaster.FindByItemCode("M-IMP");
            item.DefaultDimensionPlanId = plan.Id;
            item.Update();
            // 外观硬必选：解析链要求外观槽位先有模板
            TestDb.SeedVisualPlan(item);

            var result = new DimensionSpecImportService().Import([Row("M-IMP", "D-IMP", "12.5", "±0.05")]);
            Assert.True(result.Success);

            var effective = new PlanResolveService().FindEffectiveItems("M-IMP")
                .Where(e => e.Category == InspectPlan.CategoryDimension).ToList();
            var single = Assert.Single(effective);
            Assert.Equal(12.5m, single.StdValue);
            Assert.Equal(12.55m, single.UpperLimit);
        }
        finally { TestDb.Cleanup(dbPath); }
    }

    [Fact(DisplayName = "规格导入：文件内同料号同项目重复报错中断")]
    public void Import_DuplicateInFile_Rejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedItemAndDict();
            var result = new DimensionSpecImportService().Import([
                Row("M-IMP", "D-IMP", "50", "±0.1"),
                Row("M-IMP", "D-IMP", "51", "±0.1")
            ]);
            Assert.False(result.Success);
            Assert.Contains("重复", result.Errors[0].Message);
            Assert.Empty(ItemDimensionSpec.FindAll());
        }
        finally { TestDb.Cleanup(dbPath); }
    }
}
