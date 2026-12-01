using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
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
/// 让步接收边界四字段（P1 C-5）测试：审核端点必填校验、落库、变更留痕、非让步清空。
/// </summary>
/// <remarks>
/// 「让步接收」最容易被做成一键特采：批了之后没人知道批了哪批货、要不要隔离、要不要供应商整改。
/// 这里钉死：范围必填、四字段随审核落库、写进变更日志；改为接收/拒收时一律清空。
/// </remarks>
public class ConcessionBoundaryTests
{
    /// <summary>提交一张必然判为拒收的单（单项、单件、不合格），返回检验单 Id。</summary>
    private static Int32 CreateRejectOrder(String rc)
    {
        var submit = new InspectionOrderSubmitDto
        {
            ItemCode = "M001",
            SupplierCode = "S001",
            RCNumber = rc,
            RCLineNo = 1,
            SampleMode = SamplingService.ModeCategory,
            SampleCountVisual = 1,
            SampleCountDimension = 0,
            SampleCountFunction = 0,
            Items = new List<OrderItemSubmitDto>
            {
                new OrderItemSubmitDto
                {
                    InspectItemCode = "V001", ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                    Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                    Pieces = new List<PieceValueDto>
                    {
                        new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Fail }
                    }
                }
            }
        };

        var ok = Assert.IsType<OkObjectResult>(new InspectionOrderController().Post(submit).Result);
        return Assert.IsType<OrderSubmitResultDto>(ok.Value).OrderId;
    }

    [Fact(DisplayName = "让步边界：范围必填，缺范围返回 400 且不锁定")]
    public void Review_Concession_RequiresScope()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var orderId = CreateRejectOrder("RC-CB1");

            var bad = Assert.IsType<BadRequestObjectResult>(new InspectionOrderController()
                .Review(orderId, new DispositionReviewDto { Disposition = "Concession", Approver = "QC经理", ConcessionScope = "   " }).Result);

            Assert.Contains("让步范围", Assert.IsType<ApiError>(bad.Value).Message);
            // 400 不应产生任何副作用
            var order = InspectionOrder.FindById(orderId);
            Assert.False(order.IsLocked);
            Assert.NotEqual("Completed", order.Status);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "让步边界：四字段随审核落库，返回 DTO 回带，并写入变更日志")]
    public void Review_Concession_PersistsBoundariesAndLogs()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var orderId = CreateRejectOrder("RC-CB2");

            var ok = Assert.IsType<OkObjectResult>(new InspectionOrderController().Review(orderId, new DispositionReviewDto
            {
                Disposition = "Concession",
                Approver = "QC经理",
                Remark = "客户同意特采",
                ConcessionScope = "  PO-8801 共 120 件  ",
                IsolationRequired = true,
                ExtraVerification = "全检外观",
                SupplierActionRequired = true
            }).Result);

            var disp = Assert.IsType<DispositionResultDto>(ok.Value);
            Assert.Equal("Concession", disp.Disposition);
            Assert.Equal("PO-8801 共 120 件", disp.ConcessionScope);
            Assert.True(disp.IsolationRequired);
            Assert.Equal("全检外观", disp.ExtraVerification);
            Assert.True(disp.SupplierActionRequired);

            // 落库（去首尾空格）
            var order = InspectionOrder.FindById(orderId);
            Assert.Equal("PO-8801 共 120 件", order.ConcessionScope);
            Assert.True(order.IsolationRequired);
            Assert.Equal("全检外观", order.ExtraVerification);
            Assert.True(order.SupplierActionRequired);

            // 变更日志：四列都在留痕字段里，且范围的新值被记下来
            var logs = ChangeLog.FindAll(ChangeLog.Col.ObjectId == orderId.ToString())
                .Where(l => l.ObjectType == ChangeLogService.ObjectInspectionOrder)
                .ToList();
            Assert.Contains(logs, l => l.FieldName == "ConcessionScope" && l.NewValue == "PO-8801 共 120 件");
            Assert.Contains(logs, l => l.FieldName == "IsolationRequired");
            Assert.Contains(logs, l => l.FieldName == "SupplierActionRequired");
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    [Fact(DisplayName = "让步边界：改为确认接收时四字段一律清空，不留上一轮特采痕迹")]
    public void Review_Accept_ClearsConcessionFields()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 先造一张会被判接收的单（全合格）
            var submit = new InspectionOrderSubmitDto
            {
                ItemCode = "M001",
                SupplierCode = "S001",
                RCNumber = "RC-CB3",
                RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory,
                SampleCountVisual = 1,
                SampleCountDimension = 0,
                SampleCountFunction = 0,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "V001", ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                        Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Pass }
                        }
                    }
                }
            };
            var ctrl = new InspectionOrderController();
            var created = Assert.IsType<OrderSubmitResultDto>(Assert.IsType<OkObjectResult>(ctrl.Post(submit).Result).Value);

            // 即使前端误传了让步字段，接收也不该保留这些值
            Assert.IsType<OkObjectResult>(ctrl.Review(created.OrderId, new DispositionReviewDto
            {
                Disposition = "Accept",
                Approver = "QC",
                ConcessionScope = "不该留下的范围",
                IsolationRequired = true,
                ExtraVerification = "不该留下的验证",
                SupplierActionRequired = true
            }).Result);

            var order = InspectionOrder.FindById(created.OrderId);
            Assert.True(String.IsNullOrEmpty(order.ConcessionScope));
            Assert.False(order.IsolationRequired);
            Assert.True(String.IsNullOrEmpty(order.ExtraVerification));
            Assert.False(order.SupplierActionRequired);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }
}
