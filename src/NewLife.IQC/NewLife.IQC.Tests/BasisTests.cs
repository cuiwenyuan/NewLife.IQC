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
using NewLife.IQC.Web.Reporting;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 关键项依据 Basis（P1 C-4）测试：方案下发 → 单据快照 → 详情回填 → 报告渲染。
/// </summary>
/// <remarks>
/// 依据是「为什么这一项一票否决」的书面出处（图纸号 / 规范条款 / 客诉单），
/// 既要能从方案带下来，也要能随单据冻结（方案改版不影响已判定的追溯），
/// 打印报告时还得跟项目名一起出现在同一格里。
/// </remarks>
public class BasisTests
{
    /// <summary>给默认方案里的尺寸项补一条依据，返回 (料号, 依据文本)。</summary>
    private static String SeedPlanItemWithBasis()
    {
        TestDb.SeedPlanWithItems();

        var item = ItemMaster.FindByItemCode("M001");
        var dimItem = InspectPlanItem.FindAllByPlanId(item.DefaultVisualPlanId).First(i => i.InspectItemCode == "D001");
        dimItem.Basis = "图纸 A-102 / 第 5.2 条";
        dimItem.IsKeyItem = true;
        dimItem.Update();

        return dimItem.Basis;
    }

    [Fact(DisplayName = "关键项依据：方案查询接口下发 Basis")]
    public void InspectPlan_Get_ReturnsBasis()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var basis = SeedPlanItemWithBasis();

            var ok = Assert.IsType<OkObjectResult>(new InspectPlanController().Get("M001").Result);
            var plan = Assert.IsType<InspectPlanDto>(ok.Value);

            var dim = plan.Items.First(i => i.InspectItemCode == "D001");
            Assert.Equal(basis, dim.Basis);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "关键项依据：提交落 InspectOrderItem 快照，详情原样回填")]
    public void InspectionOrder_Post_PersistsBasisAndEchoesBack()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();
            var dto = new InspectionOrderSubmitDto
            {
                ItemCode = "M001",
                RCNumber = "RC-BS",
                RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "D001", ItemName = "长度", Category = InspectionJudger.CategoryDimension,
                        Source = SamplingService.SourceFromPlan, SampleCount = 1, Ac = 0,
                        StdValue = 50m, UpperLimit = 50.1m, LowerLimit = 49.9m, Unit = "mm", DecimalPlaces = 2,
                        IncludeUpper = true, IncludeLower = true,
                        IsKeyItem = true, Basis = "  图纸 A-102 / 第 5.2 条  ",
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = 50.00m }
                        }
                    }
                }
            };

            var created = Assert.IsType<OrderSubmitResultDto>(Assert.IsType<OkObjectResult>(ctrl.Post(dto).Result).Value);

            // 落库时去掉首尾空格，避免同一份依据因空白差异看起来「改过」
            var saved = Assert.Single(InspectOrderItem.FindAllByOrderId(created.OrderId));
            Assert.Equal("图纸 A-102 / 第 5.2 条", saved.Basis);

            var detail = Assert.IsType<InspectionOrderSubmitDto>(
                Assert.IsType<OkObjectResult>(ctrl.GetById(created.OrderId).Result).Value);
            var item = Assert.Single(detail.Items);
            Assert.Equal("图纸 A-102 / 第 5.2 条", item.Basis);
            Assert.True(item.IsKeyItem);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "关键项依据：报告项目列对关键项折行追加依据，非关键项不追加")]
    public void ReportFormat_ItemName_AppendsBasisForKeyItem()
    {
        var key = new ReportItemDto { ItemName = "长度", IsKeyItem = true, Basis = "图纸 A-102" };
        var normal = new ReportItemDto { ItemName = "外观检查", IsKeyItem = false, Basis = "图纸 A-102" };
        var keyNoBasis = new ReportItemDto { ItemName = "长度", IsKeyItem = true, Basis = "  " };

        Assert.Equal("长度\n依据：图纸 A-102", ReportFormat.ItemName(ReportLanguage.ZhCN, key));
        Assert.Equal("长度\nRef: 图纸 A-102", ReportFormat.ItemName(ReportLanguage.EnUS, key));
        // 非关键项即使误填了依据也不展示（依据只对一票否决项有意义）
        Assert.Equal("外观检查", ReportFormat.ItemName(ReportLanguage.ZhCN, normal));
        Assert.Equal("长度", ReportFormat.ItemName(ReportLanguage.ZhCN, keyNoBasis));
    }
}
