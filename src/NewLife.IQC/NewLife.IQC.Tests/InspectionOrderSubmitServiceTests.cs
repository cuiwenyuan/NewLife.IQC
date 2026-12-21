using System;
using System.Collections.Generic;
using System.IO;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// <see cref="InspectionOrderSubmitService"/> 直接单测（不经控制器）。
/// </summary>
/// <remarks>
/// 这些用例是「把编排从控制器抽到服务层」的直接收益：以前校验/查重/事务/判定全在 805 行控制器的
/// 动作方法里，只能靠 new 一个控制器再断言 HTTP 结果间接验证；现在可以按业务语义直接断言
/// <see cref="ServiceResult{T}"/> 的状态（不合法 / 不存在 / 冲突 / 成功），
/// HTTP 状态码的映射由控制器自己的 <c>Map</c> 负责，两边职责分开测。
/// </remarks>
public class InspectionOrderSubmitServiceTests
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
    #endregion

    #region 入参校验
    [Fact(DisplayName = "写入服务·提交：检验项为空返回 Invalid，不落库")]
    public void Submit_NoItems_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var result = new InspectionOrderSubmitService().Submit(new InspectionOrderSubmitDto { RCNumber = "RC-1" });

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.False(result.IsSuccess);
            Assert.Equal("至少包含一个检验项", result.Message);
            Assert.Null(result.Value);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "写入服务·提交：逐件数据为 null 返回 Invalid，不落 500")]
    public void Submit_NullPieces_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = BuildDto("RC-NULL-PIECES");
            dto.Items[0].Pieces = null;

            var result = new InspectionOrderSubmitService().Submit(dto);

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Contains("逐件数据不能为空", result.Message);
            Assert.Empty(InspectionOrder.FindAll());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "写入服务·提交：生产批号超 50 字符返回 Invalid")]
    public void Submit_LongProductionBatchNo_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = BuildDto("RC-1");
            dto.ProductionBatchNo = new String('B', InspectionOrderSubmitService.MaxProductionBatchNoLength + 1);

            var result = new InspectionOrderSubmitService().Submit(dto);

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Contains("生产批号最多", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "写入服务·提交：缺陷类型编码超 50 字符返回 Invalid 并回显该编码")]
    public void Submit_LongDefectCode_ReturnsInvalid()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = BuildDto("RC-1");
            var code = new String('D', 51);
            dto.Items[0].Pieces[0].DefectCode = code;

            var result = new InspectionOrderSubmitService().Submit(dto);

            Assert.Equal(ServiceStatus.Invalid, result.Status);
            Assert.Contains(code, result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion

    #region 目标定位
    [Fact(DisplayName = "写入服务·存草稿：草稿 Id 不存在返回 NotFound")]
    public void SaveDraft_MissingDraft_ReturnsNotFound()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = BuildDto("RC-DRAFT-MISSING");
            dto.DraftId = 987654;

            var result = new InspectionOrderSubmitService().SaveDraft(dto);

            Assert.Equal(ServiceStatus.NotFound, result.Status);
            Assert.Contains("不存在", result.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion

    #region 正常流程与状态约束
    [Fact(DisplayName = "写入服务·提交成功：判定完成置 Review，草稿态不允许删除")]
    public void Submit_ThenDeleteDraft_ReturnsConflict()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var service = new InspectionOrderSubmitService();

            var submitted = service.Submit(BuildDto("RC-OK-1"));
            Assert.True(submitted.IsSuccess, submitted.Message);
            Assert.Equal("Review", InspectionOrder.FindById(submitted.Value.OrderId).Status);

            // 已提交（Review）的单不属于「草稿」，删除必须被拒
            var deleted = service.DeleteDraft(submitted.Value.OrderId);
            Assert.Equal(ServiceStatus.Conflict, deleted.Status);
            Assert.Contains("仅草稿可删除", deleted.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "写入服务·存草稿后提交：就地转 Review，不新增第二张单")]
    public void SaveDraft_ThenSubmit_UpdatesInPlace()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var service = new InspectionOrderSubmitService();

            var draft = service.SaveDraft(BuildDto("RC-DRAFT-1"));
            Assert.True(draft.IsSuccess, draft.Message);
            Assert.Equal("Draft", draft.Value.Status);

            // 续录：带 UpdateOrderId 就地提交同一张单
            var submitDto = BuildDto("RC-DRAFT-1");
            submitDto.UpdateOrderId = draft.Value.OrderId;
            var submitted = service.Submit(submitDto);

            Assert.True(submitted.IsSuccess, submitted.Message);
            Assert.Equal(draft.Value.OrderId, submitted.Value.OrderId);

            var order = InspectionOrder.FindById(draft.Value.OrderId);
            Assert.Equal("Review", order.Status);
            // 同 RC 行同检验次序只允许一张单：就地提交不能留下草稿副本
            Assert.Single(InspectionOrder.FindAllByRCNumberAndRCLineNo("RC-DRAFT-1", 1));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "写入服务·统一抽样：三类件数按统一值落库，不再清零")]
    public void Submit_UnifiedMode_KeepsSampleCounts()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = BuildDto("RC-UNIFIED-1");
            dto.SampleMode = SamplingService.ModeUnified;
            dto.SampleCountVisual = 5;
            dto.SampleCountDimension = 5;
            dto.SampleCountFunction = 5;

            var result = new InspectionOrderSubmitService().Submit(dto);
            Assert.True(result.IsSuccess, result.Message);

            var order = InspectionOrder.FindById(result.Value.OrderId);
            Assert.Equal(5, order.SampleCountVisual);
            Assert.Equal(5, order.SampleCountDimension);
            Assert.Equal(5, order.SampleCountFunction);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion
}
