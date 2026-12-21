using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Http;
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
/// 缺陷照片分类（P1 C-3）测试：类型词表校验、落库、按类型过滤。
/// </summary>
/// <remarks>
/// 现场一张单里既有「坏在哪」的特写，也有「外箱破了」「标签贴错」的证据；
/// 混在一起后续无法按问题分层。这里钉死：空值按 Defect、非法值 400、类型可过滤。
/// </remarks>
public class DefectPhotoTypeTests
{
    /// <summary>先提交一张含外观项的最小检验单，返回单号（照片依附于已落库单据）。</summary>
    private static String CreateOrder()
    {
        var submit = new InspectionOrderSubmitDto
        {
            ItemCode = "M001",
            RCNumber = "RC-PT",
            RCLineNo = 1,
            SampleMode = SamplingService.ModeCategory,
            Items = new List<OrderItemSubmitDto>
            {
                new OrderItemSubmitDto
                {
                    InspectItemCode = "V001", ItemName = "外观检查", Category = InspectionJudger.CategoryVisual,
                    Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                    Pieces = new List<PieceValueDto>
                    {
                        new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Fail }
                    }
                }
            }
        };

        var ok = Assert.IsType<OkObjectResult>(new InspectionOrderController().Post(submit).Result);
        return Assert.IsType<OrderSubmitResultDto>(ok.Value).OrderNo;
    }

    private static DefectPhotoUploadDto BuildUpload(String orderNo, String photoType, String fileName = "ng.png")
    {
        var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        return new DefectPhotoUploadDto
        {
            OrderNo = orderNo,
            ItemName = "外观检查",
            PieceNo = 1,
            PhotoType = photoType,
            File = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "File", fileName)
        };
    }

    [Fact(DisplayName = "缺陷照片：类型落库（大小写归一）并可按类型过滤")]
    public void DefectPhoto_Upload_PersistsTypeAndFilters()
    {
        var dbPath = TestDb.NewDb();
        var photoDir = Path.Combine(AppContext.BaseDirectory, "App_Data", "DefectPhotos");
        try
        {
            TestDb.SeedPlanWithItems();
            var orderNo = CreateOrder();
            var ctrl = new DefectPhotoController();

            var defectPhoto = Assert.IsType<DefectPhotoDto>(
                Assert.IsType<OkObjectResult>(ctrl.Post(BuildUpload(orderNo, "Defect", "a.png")).Result).Value);
            var packagePhoto = Assert.IsType<DefectPhotoDto>(
                Assert.IsType<OkObjectResult>(ctrl.Post(BuildUpload(orderNo, "package", "b.png")).Result).Value);

            Assert.Equal("Defect", defectPhoto.PhotoType);
            // 大小写归一：前端传小写也要归到标准词表，否则统计分组会分裂
            Assert.Equal("Package", packagePhoto.PhotoType);
            Assert.Equal("Package", DefectPhoto.FindById(packagePhoto.Id).PhotoType);

            // 按类型过滤：只回包装那张
            var filtered = Assert.IsType<List<DefectPhotoDto>>(
                Assert.IsType<OkObjectResult>(ctrl.Get(orderNo, null, null, "Package").Result).Value);
            Assert.Single(filtered);
            Assert.Equal(packagePhoto.Id, filtered[0].Id);

            // 不过滤时两张都在
            var all = Assert.IsType<List<DefectPhotoDto>>(
                Assert.IsType<OkObjectResult>(ctrl.Get(orderNo, null, null).Result).Value);
            Assert.Equal(2, all.Count);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
            if (Directory.Exists(photoDir)) Directory.Delete(photoDir, true);
        }
    }

    [Fact(DisplayName = "缺陷照片：非法类型返回 400，不落库也不落文件")]
    public void DefectPhoto_Upload_RejectsUnknownType()
    {
        var dbPath = TestDb.NewDb();
        var photoDir = Path.Combine(AppContext.BaseDirectory, "App_Data", "DefectPhotos");
        try
        {
            TestDb.SeedPlanWithItems();
            var orderNo = CreateOrder();
            var ctrl = new DefectPhotoController();

            var bad = Assert.IsType<BadRequestObjectResult>(ctrl.Post(BuildUpload(orderNo, "BadType")).Result);
            var err = Assert.IsType<ApiError>(bad.Value);
            Assert.Equal(400, err.Code);
            Assert.Contains("不支持的照片类型", err.Message);

            Assert.Empty(DefectPhoto.FindAll());
            Assert.False(Directory.Exists(photoDir) && Directory.EnumerateFiles(photoDir, "*", SearchOption.AllDirectories).Any());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
            if (Directory.Exists(photoDir)) Directory.Delete(photoDir, true);
        }
    }

    [Fact(DisplayName = "缺陷照片：已审核锁定的单拒绝追加照片（409，不落库不落文件）")]
    public void DefectPhoto_Upload_RejectsLockedOrder()
    {
        var dbPath = TestDb.NewDb();
        var photoDir = Path.Combine(AppContext.BaseDirectory, "App_Data", "DefectPhotos");
        try
        {
            TestDb.SeedPlanWithItems();
            var orderNo = CreateOrder();
            var order = InspectionOrder.FindByOrderNo(orderNo);

            // 模拟审核处置锁定：CreateOrder 造的是外观 Fail 单（判定 Reject），按同口径审核锁定
            var reviewed = new DispositionService().Review(order.Id,
                new DispositionReviewDto { Disposition = "Reject", Approver = "QE" });
            Assert.True(reviewed.IsSuccess, reviewed.Message);
            Assert.True(InspectionOrder.FindById(order.Id).IsLocked);

            var ctrl = new DefectPhotoController();
            var conflict = Assert.IsType<ConflictObjectResult>(ctrl.Post(BuildUpload(orderNo, "Defect")).Result);
            var err = Assert.IsType<ApiError>(conflict.Value);
            Assert.Equal(409, err.Code);
            Assert.Contains("已审核锁定", err.Message);

            Assert.Empty(DefectPhoto.FindAll());
            Assert.False(Directory.Exists(photoDir) && Directory.EnumerateFiles(photoDir, "*", SearchOption.AllDirectories).Any());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
            if (Directory.Exists(photoDir)) Directory.Delete(photoDir, true);
        }
    }
}
