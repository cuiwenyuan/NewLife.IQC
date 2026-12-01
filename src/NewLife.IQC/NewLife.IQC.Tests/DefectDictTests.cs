using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Controllers.Api;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 缺陷类型字典（P1 C-2）测试：下拉取数口径 + 提交落库 + 详情回填。
/// </summary>
/// <remarks>
/// 字典本身在魔方后台维护，业务侧只读；本文件钉死三件事：
/// 停用项不下发、DefectCode 随 DefectRecord 落库、详情按件回填（续录不会丢归类）。
/// </remarks>
public class DefectDictTests
{
    /// <summary>播种 3 条类型：两条启用（外观/尺寸各一）+ 一条停用。</summary>
    private static void SeedDict()
    {
        new DefectDict { DefectCode = "SCR", DefectName = "划伤", Category = "Visual", Enable = true }.Insert();
        new DefectDict { DefectCode = "DIM", DefectName = "尺寸超差", Category = "Dimension", Enable = true }.Insert();
        new DefectDict { DefectCode = "OLD", DefectName = "已停用类型", Category = "Visual", Enable = false }.Insert();
    }

    /// <summary>最小可提交 DTO：一个目视项、一件、判不合格，带缺陷类型编码与描述。</summary>
    private static InspectionOrderSubmitDto BuildDto(String defectCode) => new()
    {
        ItemCode = "M001",
        RCNumber = "RC-D1",
        RCLineNo = 1,
        SampleMode = SamplingService.ModeUnified,
        Items = new List<OrderItemSubmitDto>
        {
            new OrderItemSubmitDto
            {
                ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                Pieces = new List<PieceValueDto>
                {
                    new PieceValueDto
                    {
                        PieceNo = 1,
                        ValueType = InspectionJudger.ValueTypeVisual,
                        PassFail = InspectionJudger.Fail,
                        DefectCode = defectCode,
                        Description = "来料表面有明显划痕"
                    }
                }
            }
        }
    };

    [Fact(DisplayName = "缺陷字典：下拉只下发启用项，停用项不出现")]
    public void DefectDict_Get_ReturnsEnabledOnly()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedDict();

            var result = new DefectDictApiController().Get(null);
            var list = Assert.IsType<List<DefectDictItemDto>>(Assert.IsType<OkObjectResult>(result.Result).Value);

            Assert.Equal(2, list.Count);
            Assert.DoesNotContain(list, d => d.DefectCode == "OLD");
            Assert.Contains(list, d => d.DefectCode == "SCR" && d.DefectName == "划伤" && d.Category == "Visual");
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷字典：按类别过滤只返回该类别")]
    public void DefectDict_Get_FilterByCategory()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            SeedDict();

            var result = new DefectDictApiController().Get("Dimension");
            var list = Assert.IsType<List<DefectDictItemDto>>(Assert.IsType<OkObjectResult>(result.Result).Value);

            Assert.Single(list);
            Assert.Equal("DIM", list[0].DefectCode);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷字典：提交带 DefectCode 时随 DefectRecord 落库，详情按件回填")]
    public void InspectionOrder_Post_PersistsDefectCodeAndEchoesBack()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();
            var created = Assert.IsType<OrderSubmitResultDto>(Assert.IsType<OkObjectResult>(ctrl.Post(BuildDto("SCR")).Result).Value);

            var defects = DefectRecord.FindAll(DefectRecord.Col.OrderId == created.OrderId);
            var defect = Assert.Single(defects);
            Assert.Equal("SCR", defect.DefectCode);
            Assert.Equal("来料表面有明显划痕", defect.Description);

            // 详情回填：续录时下拉必须能取回原值，否则再提交会把归类洗掉
            var detail = Assert.IsType<InspectionOrderSubmitDto>(
                Assert.IsType<OkObjectResult>(ctrl.GetById(created.OrderId).Result).Value);
            var piece = Assert.Single(Assert.Single(detail.Items).Pieces);
            Assert.Equal("SCR", piece.DefectCode);
            Assert.Equal("来料表面有明显划痕", piece.Description);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷字典：只选类型不写描述也落库（现场常见「选一个类型就走」）")]
    public void InspectionOrder_Post_DefectCodeWithoutDescription_StillPersists()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = BuildDto("DIM");
            dto.Items[0].Pieces[0].Description = null;

            var ctrl = new InspectionOrderController();
            var created = Assert.IsType<OrderSubmitResultDto>(Assert.IsType<OkObjectResult>(ctrl.Post(dto).Result).Value);

            var defect = Assert.Single(DefectRecord.FindAll(DefectRecord.Col.OrderId == created.OrderId));
            Assert.Equal("DIM", defect.DefectCode);
            Assert.True(String.IsNullOrEmpty(defect.Description));
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "缺陷字典：编码超过 50 字符前置拦截为 400，不落单")]
    public void InspectionOrder_Post_RejectsOverlongDefectCode()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();
            var bad = Assert.IsType<BadRequestObjectResult>(ctrl.Post(BuildDto(new String('X', 51))).Result);
            var err = Assert.IsType<ApiError>(bad.Value);

            Assert.Equal(400, err.Code);
            Assert.Contains("50", err.Message);
            Assert.Empty(InspectionOrder.FindAll());
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
