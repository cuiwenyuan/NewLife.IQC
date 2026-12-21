using System;
using System.Collections.Generic;
using System.IO;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// <see cref="DispositionService"/> 与 <see cref="RecheckService.Recheck"/> 的直接单测（不经控制器）。
/// </summary>
/// <remarks>
/// 审核与复检的规则原先写在控制器动作方法里，只能靠 new 控制器间接验证；
/// 抽到服务层后可按业务语义直接断言 <see cref="ServiceResult{T}"/> 状态。
/// </remarks>
public class DispositionAndRecheckServiceTests
{
    #region 夹具
    /// <summary>构造一个最小可提交 DTO。</summary>
    private static InspectionOrderSubmitDto BuildDto(String rc) => new()
    {
        ItemCode = "M001",
        RCNumber = rc,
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
                    new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Pass }
                }
            }
        }
    };

    /// <summary>提交一张单并返回它的 Id。</summary>
    private static Int32 NewSubmittedOrder(String rc)
    {
        var result = new InspectionOrderSubmitService().Submit(BuildDto(rc));
        Assert.True(result.IsSuccess, result.Message);
        return result.Value.OrderId;
    }
    #endregion

    #region 处置审核
    [Fact(DisplayName = "处置服务·审核：结论为空返回 Invalid")]
    public void Review_EmptyDisposition_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var id = NewSubmittedOrder("RC-DISP-1");

            var result = new DispositionService().Review(id, new DispositionReviewDto { Disposition = "  " });

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Equal("处置结论不能为空", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "处置服务·审核：结论不在 Accept/Reject/Concession 内返回 Invalid")]
    public void Review_UnknownDisposition_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var id = NewSubmittedOrder("RC-DISP-2");

            var result = new DispositionService().Review(id, new DispositionReviewDto { Disposition = "Maybe" });

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Contains("Accept / Reject / Concession", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "处置服务·审核：检验单不存在返回 NotFound")]
    public void Review_MissingOrder_ReturnsNotFound()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var result = new DispositionService().Review(987654, new DispositionReviewDto { Disposition = "Accept" });

            Assert.Equal(ServiceStatus.NotFound, result.Status);
            Assert.Contains("不存在", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "处置服务·审核：草稿单未提交不允许审核")]
    public void Review_DraftOrder_ReturnsConflict()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var draft = new InspectionOrder
            {
                OrderNo = "IQC-DRAFT-REVIEW", RCNumber = "RC-DRAFT-REVIEW",
                Status = "Draft", Disposition = "Pending", IsLocked = false
            };
            draft.Insert();

            var result = new DispositionService().Review(draft.Id,
                new DispositionReviewDto { Disposition = "Accept" });

            Assert.Equal(ServiceStatus.Conflict, result.Status);
            Assert.Contains("不能审核", result.Message);
            Assert.Equal("Draft", InspectionOrder.FindById(draft.Id).Status);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "处置服务·审核：已锁定的单再次审核返回 Conflict")]
    public void Review_LockedOrder_ReturnsConflict()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var id = NewSubmittedOrder("RC-DISP-3");
            var service = new DispositionService();

            var first = service.Review(id, new DispositionReviewDto { Disposition = "Accept", Approver = "张三" });
            Assert.True(first.IsSuccess, first.Message);
            Assert.True(first.Value.IsLocked);

            var second = service.Review(id, new DispositionReviewDto { Disposition = "Reject", Approver = "李四" });
            Assert.Equal(ServiceStatus.Conflict, second.Status);
            Assert.Contains("已锁定处置", second.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "处置服务·审核：让步接收缺批准人返回 Invalid")]
    public void Review_ConcessionWithoutApprover_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var id = NewSubmittedOrder("RC-DISP-4");

            var result = new DispositionService().Review(id, new DispositionReviewDto
            {
                Disposition = "Concession",
                ConcessionScope = "整批放行 PO-1"
            });

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Equal("让步接收必须填写批准人", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "处置服务·审核：让步接收缺范围返回 Invalid")]
    public void Review_ConcessionWithoutScope_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var id = NewSubmittedOrder("RC-DISP-5");

            var result = new DispositionService().Review(id, new DispositionReviewDto
            {
                Disposition = "Concession",
                Approver = "张三"
            });

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Contains("让步范围", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "处置服务·审核：非让步结论会清空让步边界字段")]
    public void Review_Accept_ClearsConcessionFields()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var id = NewSubmittedOrder("RC-DISP-6");

            var result = new DispositionService().Review(id, new DispositionReviewDto
            {
                Disposition = "Accept",
                Approver = "张三",
                ConcessionScope = "残留值",
                IsolationRequired = true,
                ExtraVerification = "残留值",
                SupplierActionRequired = true
            });

            Assert.True(result.IsSuccess, result.Message);
            Assert.Null(result.Value.ConcessionScope);
            Assert.Null(result.Value.ExtraVerification);
            Assert.False(result.Value.IsolationRequired);
            Assert.False(result.Value.SupplierActionRequired);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion

    #region 复检
    [Fact(DisplayName = "复检服务·发起复检：检验单不存在返回 NotFound")]
    public void Recheck_MissingOrder_ReturnsNotFound()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var result = new RecheckService().Recheck(987654);

            Assert.Equal(ServiceStatus.NotFound, result.Status);
            Assert.Contains("不存在", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "复检服务·发起复检：未完成的单返回 Conflict")]
    public void Recheck_UnfinishedOrder_ReturnsConflict()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var id = NewSubmittedOrder("RC-RECHECK-1");

            // 提交后是 Review（未锁定），此时继续录入即可，不需要复检
            var result = new RecheckService().Recheck(id);

            Assert.Equal(ServiceStatus.Conflict, result.Status);
            Assert.Contains("尚未完成", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "复检服务·发起复检：已完成单生成 InspectCount+1 的新单并指回原单")]
    public void Recheck_CompletedOrder_CreatesNextInspectCount()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var id = NewSubmittedOrder("RC-RECHECK-2");
            var reviewed = new DispositionService().Review(id, new DispositionReviewDto { Disposition = "Accept", Approver = "张三" });
            Assert.True(reviewed.IsSuccess, reviewed.Message);

            var result = new RecheckService().Recheck(id);

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(2, result.Value.InspectCount);
            Assert.Equal(reviewed.Value.OrderNo, result.Value.OriginalOrderNo);
            Assert.NotEqual(id, result.Value.OrderId);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion
}
