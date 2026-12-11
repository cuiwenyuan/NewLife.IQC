using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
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
/// Web API 控制器集成测试（SQLite 文件库，唯一连接名）。
/// 覆盖 Doc/04 三个端点：检验单提交+判定、方案查询、收货建单+幂等。
/// 通过直接调用控制器动作方法验证（无需启 TestServer），事务与判定走真实服务层。
/// </summary>
public class ApiControllerTests
{
    #region RC 号必填契约（空 RC 撞唯一索引回归防护）

    /// <summary>构造一个最小可提交 DTO：仅 Items 非空以通过结构校验，RC 号由用例指定。</summary>
    private static InspectionOrderSubmitDto BuildMinimalDto(String rc) => new()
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

    [Theory(DisplayName = "API·检验单提交：RC 号为空/空白返回 400，不落库")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void InspectionOrder_Post_RejectsBlankRCNumber(String rc)
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();
            var bad = Assert.IsType<BadRequestObjectResult>(ctrl.Post(BuildMinimalDto(rc)).Result);
            var err = Assert.IsType<ApiError>(bad.Value);
            Assert.Equal(400, err.Code);
            Assert.Contains("RC", err.Message);

            // 前置拦截：不应产生任何检验单
            Assert.Empty(InspectionOrder.FindAll());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Theory(DisplayName = "API·存草稿：RC 号为空/空白返回 400，不落库")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void InspectionOrder_Draft_RejectsBlankRCNumber(String rc)
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();
            var bad = Assert.IsType<BadRequestObjectResult>(ctrl.Draft(BuildMinimalDto(rc)).Result);
            var err = Assert.IsType<ApiError>(bad.Value);
            Assert.Equal(400, err.Code);
            Assert.Contains("RC", err.Message);

            Assert.Empty(InspectionOrder.FindAll());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    #endregion

    #region POST /api/inspection-order
    [Fact(DisplayName = "API·检验单提交：落库 + 三级判定 + 整批结论 + 录入标记")]
    public void InspectionOrder_Post_SavesAndJudges()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 外观 2 件全合格 + 尺寸 3 件（1 件超差，关键项）→ 整批 Reject + 关键项否决 + 禁止让步
            var dto = new InspectionOrderSubmitDto
            {
                ItemCode = "M001",
                SupplierCode = "S001",
                RCNumber = "RC-X",
                RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory,
                SampleCountVisual = 2,
                SampleCountDimension = 3,
                SampleCountFunction = 0,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "V001", ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                        Source = SamplingService.SourceCustom, SampleCount = 2, Ac = 0,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Pass },
                            new PieceValueDto { PieceNo = 2, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Pass }
                        }
                    },
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "D001", ItemName = "长度", Category = InspectionJudger.CategoryDimension,
                        Source = SamplingService.SourceCustom, UpperLimit = 50.10m, LowerLimit = 49.90m,
                        DecimalPlaces = 2, IncludeUpper = true, IncludeLower = true, Ac = 0,
                        IsKeyItem = true, ForbidConcession = true, SampleCount = 3,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = 50.00m },
                            new PieceValueDto { PieceNo = 2, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = 50.05m },
                            new PieceValueDto { PieceNo = 3, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = 51.00m } // 超差
                        }
                    }
                }
            };

            var ctrl = new InspectionOrderController();
            var action = ctrl.Post(dto);
            var ok = Assert.IsType<OkObjectResult>(action.Result);
            var result = Assert.IsType<OrderSubmitResultDto>(ok.Value);

            // L3 整批：尺寸关键项 1 件超差 → Reject + 关键项否决 + 禁止让步
            Assert.Equal("Reject", result.Disposition);
            Assert.True(result.HasKeyItemFail);
            Assert.True(result.ForbidConcession);
            Assert.Equal(2, result.Items.Count);

            // 落库校验
            var order = InspectionOrder.Find(InspectionOrder.Col.OrderNo == result.OrderNo);
            Assert.NotNull(order);
            Assert.Equal("Reject", order.Disposition);
            Assert.Equal("Review", order.Status); // 提交即判定完成、待人工审核/处置（FR-06/FR-07）
            Assert.StartsWith("IQC-", order.OrderNo);

            var items = InspectOrderItem.FindAll(InspectOrderItem.Col.OrderId == order.Id).ToList();
            var dim = items.Find(i => i.Category == "Dimension");
            var vis = items.Find(i => i.Category == "Visual");
            Assert.Equal(InspectionJudger.Fail, dim.ItemResult); // 1/3 超差 → Fail
            Assert.Equal(InspectionJudger.Pass, vis.ItemResult);

            // 数值记录录入标记（D-01）：MeasureValue 有值 → PassFail=Pass
            var dimRecords = InspectRecord.FindAll(InspectRecord.Col.ItemId == dim.Id).ToList();
            Assert.Equal(3, dimRecords.Count);
            Assert.All(dimRecords, r => Assert.Equal(InspectionJudger.Pass, r.PassFail));

            // 逐件网格校验：尺寸 3 行末件确为超差 Fail 行（由 judger 重算，记录本身存值）
            Assert.Contains(dimRecords, r => r.MeasureValue == 51.00m);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·继续检验：待检验单带 UpdateOrderId 就地提交，保留单号与检验次序")]
    public void InspectionOrder_Post_UpdatePendingOrder_InPlace()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 模拟收货单服务预建的待检验单：已占用 RC 行，InspectCount=1
            var pending = new InspectionOrder
            {
                OrderNo = SamplingService.GenerateOrderNo(),
                RCNumber = "RC-CONT",
                RCLineNo = 1,
                InspectCount = 1,
                ItemCode = "M001",
                SupplierCode = "S001",
                Status = "Pending",
                Disposition = "Pending",
                IsLocked = false
            };
            pending.Insert();

            var dto = BuildMinimalDto("RC-CONT");
            dto.SupplierCode = "S001";
            dto.UpdateOrderId = pending.Id;

            var ok = Assert.IsType<OkObjectResult>(new InspectionOrderController().Post(dto).Result);
            var result = Assert.IsType<OrderSubmitResultDto>(ok.Value);

            // 单号不变、状态推进到待审核、检验次序不变、库里只有一张该 RC 行的单
            Assert.Equal(pending.OrderNo, result.OrderNo);
            var updated = InspectionOrder.FindById(pending.Id);
            Assert.NotNull(updated);
            Assert.Equal("Review", updated.Status);
            Assert.Equal(1, updated.InspectCount);
            Assert.Equal(pending.OrderNo, updated.OrderNo);
            Assert.Single(InspectionOrder.FindAll(InspectionOrder.Col.RCNumber == "RC-CONT" & InspectionOrder.Col.RCLineNo == 1));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·继续检验：非 Pending/InProgress 单就地提交返回 409")]
    public void InspectionOrder_Post_Update_RejectsCompletedOrder()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var completed = new InspectionOrder
            {
                OrderNo = SamplingService.GenerateOrderNo(),
                RCNumber = "RC-DONE",
                RCLineNo = 1,
                InspectCount = 1,
                ItemCode = "M001",
                Status = "Completed",
                Disposition = "Accept",
                IsLocked = true
            };
            completed.Insert();

            var dto = BuildMinimalDto("RC-DONE");
            dto.UpdateOrderId = completed.Id;
            Assert.IsType<ConflictObjectResult>(new InspectionOrderController().Post(dto).Result);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·检验单提交：同一 RC 行重复提交返回 409")]
    public void InspectionOrder_Post_Conflict_WhenDuplicateRcLine()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = new InspectionOrderSubmitDto
            {
                ItemCode = "M001",
                RCNumber = "RC-DUP",
                RCLineNo = 1,
                SampleMode = SamplingService.ModeUnified,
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

            // 首次提交成功
            Assert.IsType<OkObjectResult>(ctrl.Post(dto).Result);

            // 同一 RC 行再次提交 → 409（提前拦截数据库唯一约束，给出可读提示）
            var second = ctrl.Post(dto);
            var conflict = Assert.IsType<ConflictObjectResult>(second.Result);
            Assert.Equal(409, conflict.StatusCode);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion

    #region GET /api/inspect-plan
    [Fact(DisplayName = "API·方案查询：返回已发布默认方案适用项")]
    public void InspectPlan_Get_ReturnsItems()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var ctrl = new InspectPlanController();
            var action = ctrl.Get("M001");
            var ok = Assert.IsType<OkObjectResult>(action.Result);
            var dto = Assert.IsType<InspectPlanDto>(ok.Value);

            Assert.Equal("M001", dto.ItemCode);
            Assert.Equal(1, dto.Version);
            Assert.Equal(2, dto.Items.Count);
            Assert.Contains(dto.Items, i => i.Category == "Dimension" && i.ItemName == "长度");
            Assert.Contains(dto.Items, i => i.Category == "Visual" && i.ItemName == "外观检查");
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·方案查询：无方案返回 404")]
    public void InspectPlan_Get_NotFound_WhenMissing()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectPlanController();
            var action = ctrl.Get("NO-SUCH");
            Assert.IsType<NotFoundObjectResult>(action.Result);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion

    #region POST /api/receipt
    [Fact(DisplayName = "API·收货建单：生成检验单且外部单号幂等")]
    public void Receipt_Post_GeneratesAndIdempotent()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();

            var ctrl = new ReceiptController();
            var dto = new ReceiptSubmitDto
            {
                RCNumber = "RC-001",
                SupplierCode = "S001",
                ExternalReceiptId = "EXT-001",
                Source = "Api",
                Lines = new List<ReceiptLineDto>
                {
                    new ReceiptLineDto { RCLineNo = 1, ItemCode = "M001", ReceivedQty = 10 }
                }
            };

            var first = ctrl.Post(dto);
            var ok1 = Assert.IsType<OkObjectResult>(first.Result);
            var r1 = Assert.IsType<ReceiptGenResult>(ok1.Value);
            Assert.False(r1.IsDuplicate);
            Assert.Single(r1.OrderNos);

            // 重复推送（相同 ExternalReceiptId）→ 幂等命中
            var second = ctrl.Post(dto);
            var ok2 = Assert.IsType<OkObjectResult>(second.Result);
            var r2 = Assert.IsType<ReceiptGenResult>(ok2.Value);
            Assert.True(r2.IsDuplicate);
            Assert.Empty(r2.OrderNos);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    #endregion

    #region GET /api/receipt/lookup（录入页 RC 快速带入）

    [Theory(DisplayName = "API·RC 查询：RC 为空返回 400，查无收货单返回 404")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Receipt_Lookup_RejectsBlankRC(String rc)
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new ReceiptController();
            var bad = Assert.IsType<BadRequestObjectResult>(ctrl.Lookup(rc).Result);
            var err = Assert.IsType<ApiError>(bad.Value);
            Assert.Equal(400, err.Code);
            Assert.Contains("RC", err.Message);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·RC 查询：查无收货单返回 404")]
    public void Receipt_Lookup_MissingRCReturns404()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new ReceiptController();
            var notFound = Assert.IsType<NotFoundObjectResult>(ctrl.Lookup("RC-NOT-EXIST").Result);
            var err = Assert.IsType<ApiError>(notFound.Value);
            Assert.Equal(404, err.Code);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·RC 查询：带出抬头与料号，已有检验单行回传单号")]
    public void Receipt_Lookup_ReturnsHeaderLinesAndExistingOrder()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();
            new Supplier { SupplierCode = "S001", Name = "测试供应商", Enable = true }.Insert();

            var ctrl = new ReceiptController();
            var gen = Assert.IsType<OkObjectResult>(ctrl.Post(new ReceiptSubmitDto
            {
                RCNumber = "RC-LK-001",
                SupplierCode = "S001",
                PONumber = "PO-LK-001",
                ExternalReceiptId = "EXT-LK-001",
                Source = "Api",
                Lines = new List<ReceiptLineDto>
                {
                    new ReceiptLineDto
                    {
                        RCLineNo = 1, ItemCode = "M001", PONumber = "PO-LK-001",
                        POLineNo = "10", SequenceNo = 1, OrderQty = 10, ReceivedQty = 10
                    }
                }
            }).Result);
            var genDto = Assert.IsType<ReceiptGenResult>(gen.Value);

            var ok = Assert.IsType<OkObjectResult>(ctrl.Lookup("RC-LK-001").Result);
            var dto = Assert.IsType<ReceiptLookupDto>(ok.Value);
            Assert.Equal("RC-LK-001", dto.RCNumber);
            Assert.Equal("PO-LK-001", dto.PONumber);
            Assert.Equal("测试供应商", dto.SupplierName);
            var line = Assert.Single(dto.Lines);
            Assert.Equal("M001", line.ItemCode);
            Assert.Equal("测试物料", line.ItemName);
            Assert.True(line.HasInspectionOrder);
            Assert.Equal(genDto.OrderNos[0], line.ExistingOrderNo);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·RC 查询：未建单的行 HasInspectionOrder=false，可带入")]
    public void Receipt_Lookup_NewLineIsAvailable()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            TestDb.SeedPlanWithItems();
            new Receipt
            {
                RCNumber = "RC-LK-002", PONumber = "PO-LK-002", SupplierCode = "S002",
                ReceivedQty = 5, ReceiptDate = DateTime.Today, Status = "Pending",
                ExternalReceiptId = "EXT-LK-002", Source = "Manual"
            }.Insert();
            new ReceiptLine
            {
                RCNumber = "RC-LK-002", RCLineNo = 2, PONumber = "PO-LK-002",
                POLineNo = "20", SequenceNo = 1, ItemCode = "M001",
                OrderQty = 5, ReceivedQty = 5, InspectCount = 0
            }.Insert();

            var ok = Assert.IsType<OkObjectResult>(new ReceiptController().Lookup("RC-LK-002").Result);
            var dto = Assert.IsType<ReceiptLookupDto>(ok.Value);
            var line = Assert.Single(dto.Lines);
            Assert.Equal(2, line.RCLineNo);
            Assert.False(line.HasInspectionOrder);
            Assert.Null(line.ExistingOrderNo);
            Assert.False(line.HasFrozenPlan);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    #endregion

    [Fact(DisplayName = "API·检验单提交：性能型(Function)标记不合格应判 Fail（P0-1 修复）+ 英文 ValueType 归一化（P0-2）")]
    public void InspectionOrder_Post_FunctionItem_FailIsHonored()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 性能项 2 件，第 2 件标记 Fail；ValueType 用英文 "Function"（契约英文化 P0-2）
            var dto = new InspectionOrderSubmitDto
            {
                ItemCode = "M001",
                RCNumber = "RC-FN",
                RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "F001", ItemName = "性能测试", Category = InspectionJudger.CategoryFunction,
                        Source = SamplingService.SourceCustom, SampleCount = 2, Ac = 0,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto { PieceNo = 1, ValueType = "Function", PassFail = InspectionJudger.Pass },
                            new PieceValueDto { PieceNo = 2, ValueType = "Function", PassFail = InspectionJudger.Fail }
                        }
                    }
                }
            };

            var ctrl = new InspectionOrderController();
            var action = ctrl.Post(dto);
            var ok = Assert.IsType<OkObjectResult>(action.Result);
            var result = Assert.IsType<OrderSubmitResultDto>(ok.Value);

            // 1/2 件性能不合格 → 单项 Fail → 整批 Reject
            Assert.Equal("Reject", result.Disposition);
            var item = result.Items.Single();
            Assert.Equal(InspectionJudger.Fail, item.ItemResult);

            // 落库校验：记录 PassFail 应保留 Fail（修复前性能型被覆盖为数值默认 None→Pass）
            var order = InspectionOrder.Find(InspectionOrder.Col.OrderNo == result.OrderNo);
            var oi = InspectOrderItem.Find(InspectOrderItem.Col.OrderId == order.Id);
            var recs = InspectRecord.FindAll(InspectRecord.Col.ItemId == oi.Id).ToList();
            Assert.Contains(recs, r => r.PassFail == InspectionJudger.Fail && r.PieceNo == 2);
            // 归一化后存储为内部中文常量「性能」
            Assert.All(recs, r => Assert.Equal(InspectionJudger.ValueTypeFunction, r.ValueType));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    #region GET /api/item-masters
    [Fact(DisplayName = "API·物料查询：返回启用物料，关键字模糊匹配，禁用项不出现")]
    public void ItemMasters_Get_ReturnsActive()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            new Supplier { SupplierCode = "S001", Name = "鸿运精密", Enable = true }.Insert();
            new ItemMaster { ItemCode = "M001", ItemName = "不锈钢螺栓", Specification = "M6×20", Unit = "PCS", DefaultSupplierCode = "S001", Enable = true }.Insert();
            new ItemMaster { ItemCode = "M002", ItemName = "工程塑料壳", Specification = "ABS", Unit = "PCS", Enable = true }.Insert();
            new ItemMaster { ItemCode = "M003", ItemName = "已停用物料", Enable = false }.Insert();

            var ctrl = new ItemMasterController();

            // 无关键字：返回 2 条启用物料（M003 禁用不出现），按编码升序
            var all = Assert.IsType<OkObjectResult>(ctrl.Get(null).Result);
            var allList = Assert.IsType<List<ItemMasterDto>>(all.Value);
            Assert.Equal(2, allList.Count);
            Assert.Equal("M001", allList[0].ItemCode);

            // 供应商名称联表带出
            var m1 = allList.Find(m => m.ItemCode == "M001");
            Assert.Equal("鸿运精密", m1.DefaultSupplierName);

            // 关键字过滤（不区分大小写，按名称匹配中文）
            var filtered = Assert.IsType<OkObjectResult>(ctrl.Get("塑料").Result);
            var fList = Assert.IsType<List<ItemMasterDto>>(filtered.Value);
            Assert.Single(fList);
            Assert.Equal("M002", fList[0].ItemCode);

            // 按编码关键字过滤
            var byCode = Assert.IsType<OkObjectResult>(ctrl.Get("M001").Result);
            var cList = Assert.IsType<List<ItemMasterDto>>(byCode.Value);
            Assert.Single(cList);
            Assert.Equal("M001", cList[0].ItemCode);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }
    #endregion

    #region 缺陷照片 POST /api/defect-photo（P1-2）
    [Fact(DisplayName = "API·缺陷照片：上传 + 列表 + 取图字节")]
    public void DefectPhoto_Upload_List_And_Serve()
    {
        var dbPath = TestDb.NewDb();
        var photoDir = Path.Combine(AppContext.BaseDirectory, "App_Data", "DefectPhotos");
        try
        {
            TestDb.SeedPlanWithItems();

            // 先提交一张含外观项（ItemName=外观检查）的检验单
            var orderCtrl = new InspectionOrderController();
            var submit = new InspectionOrderSubmitDto
            {
                ItemCode = "M001",
                RCNumber = "RC-PH",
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
            var ok = Assert.IsType<OkObjectResult>(orderCtrl.Post(submit).Result);
            var result = Assert.IsType<OrderSubmitResultDto>(ok.Value);
            var orderNo = result.OrderNo;

            // 直接构造 DTO（单元测试不跑模型绑定管线，故手动填充，含 IFormFile）
            var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            var stream = new MemoryStream(bytes);
            var ctrl = new DefectPhotoController();
            var uploadDto = new DefectPhotoUploadDto
            {
                OrderNo = orderNo,
                ItemName = "外观检查",
                PieceNo = 1,
                File = new FormFile(stream, 0, bytes.Length, "File", "ng1.png")
            };

            var up = Assert.IsType<OkObjectResult>(ctrl.Post(uploadDto).Result);
            var dto = Assert.IsType<DefectPhotoDto>(up.Value);
            Assert.Equal(orderNo, dto.OrderNo);
            Assert.Equal("外观检查", dto.ItemName);
            Assert.Equal(1, dto.PieceNo);
            Assert.Equal(1, dto.SeqInPiece);
            // 未指定类型时落默认值 Defect（与 DB 默认一致），前端老版本不传也不会留空
            Assert.Equal("Defect", dto.PhotoType);
            Assert.StartsWith("/api/defect-photo/", dto.Url);

            // 列表
            var listAct = ctrl.Get(orderNo, null, null);
            var list = Assert.IsType<OkObjectResult>(listAct.Result);
            var photos = Assert.IsType<List<DefectPhotoDto>>(list.Value);
            Assert.Single(photos);

            // 取图字节
            var fileAct = ctrl.File(dto.Id);
            var pf = Assert.IsType<PhysicalFileResult>(fileAct);
            Assert.Equal("image/png", pf.ContentType);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
            if (Directory.Exists(photoDir)) Directory.Delete(photoDir, true);
        }
    }
    #endregion

    #region POST /api/inspection-order/{id}/disposition

    [Fact(DisplayName = "API·处置：拒收单让步接收需批准人，锁定后返回结果")]
    public void InspectionOrder_Review_Concession_RequiresApprover_ThenLocks()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var submit = new InspectionOrderSubmitDto
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = "RC-REV", RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory, SampleCountVisual = 2, SampleCountDimension = 0, SampleCountFunction = 0,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "V001", ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                        Source = SamplingService.SourceCustom, SampleCount = 2, Ac = 0,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Fail },
                            new PieceValueDto { PieceNo = 2, ValueType = InspectionJudger.ValueTypeVisual, PassFail = InspectionJudger.Pass }
                        }
                    }
                }
            };
            var ctrl = new InspectionOrderController();
            var post = Assert.IsType<OkObjectResult>(ctrl.Post(submit).Result);
            var res = Assert.IsType<OrderSubmitResultDto>(post.Value);
            Assert.Equal("Reject", res.Disposition);
            var orderId = res.OrderId;

            // 让步接收但不填批准人 → 400
            var noApprover = Assert.IsType<BadRequestObjectResult>(ctrl.Review(orderId, new DispositionReviewDto { Disposition = "Concession" }).Result);
            Assert.Equal(400, noApprover.StatusCode);

            // 让步接收还差「让步范围」→ 400（C-5：没写范围的让步等于没有边界的特采）
            var noScope = Assert.IsType<BadRequestObjectResult>(
                ctrl.Review(orderId, new DispositionReviewDto { Disposition = "Concession", Approver = "QC经理" }).Result);
            Assert.Contains("让步范围", Assert.IsType<ApiError>(noScope.Value).Message);

            // 批准人 + 范围齐全 → 200 + 锁定
            var ok = Assert.IsType<OkObjectResult>(ctrl.Review(orderId, new DispositionReviewDto
            {
                Disposition = "Concession", Approver = "QC经理", ConcessionScope = "PO-8801 共 120 件"
            }).Result);
            var disp = Assert.IsType<DispositionResultDto>(ok.Value);
            Assert.Equal("Concession", disp.Disposition);
            Assert.True(disp.IsLocked);
            Assert.Equal("QC经理", disp.Approver);

            // 已锁定再处置 → 409
            var locked = Assert.IsType<ConflictObjectResult>(ctrl.Review(orderId, new DispositionReviewDto { Disposition = "Reject", Approver = "x" }).Result);
            Assert.Equal(409, locked.StatusCode);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·处置：拒收单不可直接改为接收（须复检）")]
    public void InspectionOrder_Review_RejectToAccept_Rejected()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var submit = new InspectionOrderSubmitDto
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = "RC-REV2", RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory, SampleCountVisual = 1, SampleCountDimension = 0, SampleCountFunction = 0,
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
            var ctrl = new InspectionOrderController();
            var post = Assert.IsType<OkObjectResult>(ctrl.Post(submit).Result);
            var orderId = Assert.IsType<OrderSubmitResultDto>(post.Value).OrderId;

            // 拒收改接收 → 409（反向覆盖须走复检）
            var r = Assert.IsType<ConflictObjectResult>(ctrl.Review(orderId, new DispositionReviewDto { Disposition = "Accept", Approver = "x" }).Result);
            Assert.Equal(409, r.StatusCode);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·处置：不存在的检验单返回 404")]
    public void InspectionOrder_Review_NotFound()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();
            var nf = Assert.IsType<NotFoundObjectResult>(ctrl.Review(99999, new DispositionReviewDto { Disposition = "Accept" }).Result);
            Assert.Equal(404, nf.StatusCode);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    #endregion

    #region P2：查询 / 草稿 / 报告

    [Fact(DisplayName = "API·检验单查询：四维筛选 + 分页")]
    public void InspectionOrder_Get_FiltersAndPaginates()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();
            // 3 张不同物料的合格检验单（RC 唯一避免 409）
            SubmitPassing(ctrl, "M001", "RC-Q1", "S001");
            SubmitPassing(ctrl, "M002", "RC-Q2", "S001");
            SubmitPassing(ctrl, "M001", "RC-Q3", "S002");

            // 物料筛选：M001 → 2 条
            var byMat = Assert.IsType<OkObjectResult>(ctrl.Get(new InspectionOrderQueryDto { ItemCode = "M001" }).Result);
            var matRes = Assert.IsType<PagedResult<InspectionOrderListItemDto>>(byMat.Value);
            Assert.Equal(2, matRes.Total);
            Assert.All(matRes.Items, i => Assert.Equal("M001", i.ItemCode));

            // 无匹配
            var none = Assert.IsType<OkObjectResult>(ctrl.Get(new InspectionOrderQueryDto { ItemCode = "ZZZ" }).Result);
            Assert.Equal(0, Assert.IsType<PagedResult<InspectionOrderListItemDto>>(none.Value).Total);

            // 供应商筛选：S001 → 2 条
            var bySup = Assert.IsType<OkObjectResult>(ctrl.Get(new InspectionOrderQueryDto { SupplierCode = "S001" }).Result);
            Assert.Equal(2, Assert.IsType<PagedResult<InspectionOrderListItemDto>>(bySup.Value).Total);

            // 分页：PageSize=2 → 第一页 2 条，Total=3，TotalPages=2
            var paged = Assert.IsType<OkObjectResult>(ctrl.Get(new InspectionOrderQueryDto { PageSize = 2, PageIndex = 1 }).Result);
            var pRes = Assert.IsType<PagedResult<InspectionOrderListItemDto>>(paged.Value);
            Assert.Equal(2, pRes.Items.Count);
            Assert.Equal(3, pRes.Total);
            Assert.Equal(2, pRes.TotalPages);
            Assert.Equal(1, pRes.PageIndex);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·草稿：保存但跳过判定（Status=Draft，未出结论）")]
    public void InspectionOrder_Draft_SavesWithoutJudgment()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = new InspectionOrderSubmitDto
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = "RC-DR", RCLineNo = 1,
                SampleMode = SamplingService.ModeUnified,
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

            var ctrl = new InspectionOrderController();
            var action = ctrl.Draft(dto);
            var ok = Assert.IsType<OkObjectResult>(action.Result);
            var result = Assert.IsType<DraftResultDto>(ok.Value);
            Assert.Equal("Draft", result.Status);

            // 落库校验：草稿未判定
            var order = InspectionOrder.Find(InspectionOrder.Col.OrderNo == result.OrderNo);
            Assert.NotNull(order);
            Assert.Equal("Draft", order.Status);
            Assert.Equal("Pending", order.Disposition); // 未出整批结论
            Assert.False(order.IsLocked);

            var items = InspectOrderItem.FindAll(InspectOrderItem.Col.OrderId == order.Id).ToList();
            Assert.Single(items);
            Assert.Equal(InspectionJudger.Pending, items[0].ItemResult); // 未跑 L2 判定
            var recs = InspectRecord.FindAll(InspectRecord.Col.ItemId == items[0].Id).ToList();
            Assert.Single(recs);
            Assert.Equal(InspectionJudger.Fail, recs[0].PassFail); // 逐件记录仍按录入保存
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·草稿续录：带 DraftId 就地更新，不新建单据（唯一索引回归）")]
    public void InspectionOrder_Draft_WithDraftID_UpdatesInPlace()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();

            InspectionOrderSubmitDto BuildDto(String rcNumber, String inspectItemCode, String itemName, String passFail) => new()
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = rcNumber, RCLineNo = 1,
                SampleMode = SamplingService.ModeUnified,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = inspectItemCode, ItemName = itemName, Category = InspectionJudger.CategoryVisual,
                        Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual, PassFail = passFail }
                        }
                    }
                }
            };

            // 首次保存草稿
            var first = Assert.IsType<OkObjectResult>(ctrl.Draft(BuildDto("RC-UPD", "V001", "外观", InspectionJudger.Pass)).Result);
            var firstRes = Assert.IsType<DraftResultDto>(first.Value);

            // 续录：同一 RC 行 + 带 DraftId → 必须就地更新。
            // 若实现成「先建新单、再删旧草稿」，插入阶段就会撞唯一索引
            // IU_InspectionOrder_RCNumber_RCLineNo_InspectCount 抛 XSqlException。
            var second = BuildDto("RC-UPD", "V002", "划痕", InspectionJudger.Fail);
            second.DraftId = firstRes.OrderId;
            var updated = Assert.IsType<OkObjectResult>(ctrl.Draft(second).Result);
            var updatedRes = Assert.IsType<DraftResultDto>(updated.Value);

            Assert.Equal(firstRes.OrderId, updatedRes.OrderId);   // 同一张单，Id 不变
            Assert.Equal(firstRes.OrderNo, updatedRes.OrderNo);   // 单号不跳号
            Assert.Equal("Draft", updatedRes.Status);

            // 该 RC 行仍然只有一张单
            var rows = InspectionOrder.FindAll(InspectionOrder.Col.RCNumber == "RC-UPD").ToList();
            Assert.Single(rows);

            // 子表按新内容重建：旧项已删除，新项生效
            var items = InspectOrderItem.FindAll(InspectOrderItem.Col.OrderId == firstRes.OrderId).ToList();
            Assert.Single(items);
            Assert.Equal("划痕", items[0].ItemName);
            var recs = InspectRecord.FindAll(InspectRecord.Col.ItemId == items[0].Id).ToList();
            Assert.Single(recs);
            Assert.Equal(InspectionJudger.Fail, recs[0].PassFail);

            // 已提交的单不能改回草稿 → 409（换一个 RC 行，避开草稿占位）
            var submitted = Assert.IsType<OkObjectResult>(ctrl.Post(BuildDto("RC-UPD-SUB", "V003", "外观", InspectionJudger.Pass)).Result);
            var submittedId = Assert.IsType<OrderSubmitResultDto>(submitted.Value).OrderId;
            var conflict = BuildDto("RC-UPD-SUB", "V004", "外观", InspectionJudger.Pass);
            conflict.DraftId = submittedId;
            Assert.IsType<ConflictObjectResult>(ctrl.Draft(conflict).Result);

            // 不存在的草稿 → 404
            var missing = BuildDto("RC-UPD-NONE", "V005", "外观", InspectionJudger.Pass);
            missing.DraftId = 99999;
            Assert.IsType<NotFoundObjectResult>(ctrl.Draft(missing).Result);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·新建草稿：同 RC 行被占用返回 409 可读提示，不再落 500")]
    public void InspectionOrder_Draft_NewDraft_RCAlreadyTaken_ReturnsConflict()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();

            InspectionOrderSubmitDto BuildDto(String rcNumber) => new()
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = rcNumber, RCLineNo = 1,
                SampleMode = SamplingService.ModeUnified,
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

            // ① 正式检验单已占用该 RC 行：再存草稿应 409 并提示走复检，而不是撞唯一索引落 500
            var submitted = Assert.IsType<OkObjectResult>(ctrl.Post(BuildDto("RC-TAKEN")).Result);
            var submittedNo = Assert.IsType<OrderSubmitResultDto>(submitted.Value).OrderNo;
            var conflict = Assert.IsType<ConflictObjectResult>(ctrl.Draft(BuildDto("RC-TAKEN")).Result);
            var err = Assert.IsType<ApiError>(conflict.Value);
            Assert.Contains(submittedNo, err.Message);
            Assert.Contains("复检", err.Message);
            Assert.Single(InspectionOrder.FindAll(InspectionOrder.Col.RCNumber == "RC-TAKEN").ToList());

            // ② 草稿已占用该 RC 行：再新建草稿应 409 并提示去检验单查询续录（带 DraftId 才就地更新）
            var firstDraft = Assert.IsType<OkObjectResult>(ctrl.Draft(BuildDto("RC-DRAFT")).Result);
            var draftNo = Assert.IsType<DraftResultDto>(firstDraft.Value).OrderNo;
            var conflict2 = Assert.IsType<ConflictObjectResult>(ctrl.Draft(BuildDto("RC-DRAFT")).Result);
            var err2 = Assert.IsType<ApiError>(conflict2.Value);
            Assert.Contains(draftNo, err2.Message);
            Assert.Contains("检验单查询", err2.Message);
            Assert.Single(InspectionOrder.FindAll(InspectionOrder.Col.RCNumber == "RC-DRAFT").ToList());
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·不合格描述：逐件提交落 DefectRecord，详情回填，草稿续录不重复")]
    public void InspectionOrder_DefectDescription_PersistsAndRoundTrips()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();

            InspectionOrderSubmitDto BuildDto(String rcNumber, String description) => new()
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = rcNumber, RCLineNo = 1,
                SampleMode = SamplingService.ModeUnified,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "V001", ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                        Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto
                            {
                                PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual,
                                PassFail = InspectionJudger.Fail, Description = description
                            }
                        }
                    }
                }
            };

            // ① 提交：描述按「检验项 + 第几件」落 DefectRecord
            var submitted = Assert.IsType<OkObjectResult>(ctrl.Post(BuildDto("RC-DEFECT", "第1件外壳划痕")).Result);
            var result = Assert.IsType<OrderSubmitResultDto>(submitted.Value);
            var defects = DefectRecord.FindAll(DefectRecord.Col.OrderId == result.OrderId).ToList();
            Assert.Single(defects);
            Assert.Equal("第1件外壳划痕", defects[0].Description);
            Assert.Equal(1, defects[0].PieceNo);

            // ② 详情回填：原样带出，供草稿续录/继续检验继续编辑
            var detail = Assert.IsType<OkObjectResult>(ctrl.GetById(result.OrderId).Result);
            var dto = Assert.IsType<InspectionOrderSubmitDto>(detail.Value);
            Assert.Equal("第1件外壳划痕", dto.Items[0].Pieces[0].Description);

            // ③ 草稿续录改描述：RemoveChildren 先清旧再重建，唯一索引不撞键且内容更新
            var first = Assert.IsType<OkObjectResult>(ctrl.Draft(BuildDto("RC-DEFECT-DRAFT", "初版描述")).Result);
            var firstId = Assert.IsType<DraftResultDto>(first.Value).OrderId;
            var update = BuildDto("RC-DEFECT-DRAFT", "改后描述");
            update.DraftId = firstId;
            Assert.IsType<OkObjectResult>(ctrl.Draft(update).Result);
            var after = DefectRecord.FindAll(DefectRecord.Col.OrderId == firstId).ToList();
            Assert.Single(after);
            Assert.Equal("改后描述", after[0].Description);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·草稿就地提交：保留单号并把草稿阶段照片重挂到新检验项")]
    public void InspectionOrder_SubmitDraftInPlace_KeepsPhotos()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();

            InspectionOrderSubmitDto BuildDto() => new()
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = "RC-DRAFT-PHOTO", RCLineNo = 1,
                SampleMode = SamplingService.ModeUnified,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "V001", ItemName = "外观", Category = InspectionJudger.CategoryVisual,
                        Source = SamplingService.SourceCustom, SampleCount = 1, Ac = 0,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto
                            {
                                PieceNo = 1, ValueType = InspectionJudger.ValueTypeVisual,
                                PassFail = InspectionJudger.Fail, Description = "划痕"
                            }
                        }
                    }
                }
            };

            // 录入阶段存草稿并传照片（照片按当时的 ItemId 关联）
            var draft = Assert.IsType<DraftResultDto>(
                Assert.IsType<OkObjectResult>(ctrl.Draft(BuildDto()).Result).Value);
            var oldItem = Assert.Single(InspectOrderItem.FindAllByOrderId(draft.OrderId));
            var photo = new DefectPhoto
            {
                OrderId = draft.OrderId,
                ItemId = oldItem.Id,
                PieceNo = 1,
                SeqInPiece = 1,
                FileName = "ng.jpg",
                FilePath = "App_Data/DefectPhotos/test/ng.jpg"
            };
            photo.Insert();

            // 就地提交草稿（不再删草稿重建单）
            var submitDto = BuildDto();
            submitDto.UpdateOrderId = draft.OrderId;
            var submitted = Assert.IsType<OrderSubmitResultDto>(
                Assert.IsType<OkObjectResult>(ctrl.Post(submitDto).Result).Value);
            Assert.Equal(draft.OrderId, submitted.OrderId);
            Assert.Equal(draft.OrderNo, submitted.OrderNo);

            // 照片保留，且 ItemId 已重挂到重建后的新检验项
            var afterPhoto = DefectPhoto.FindById(photo.Id);
            Assert.NotNull(afterPhoto);
            Assert.Equal(draft.OrderId, afterPhoto.OrderId);
            var newItem = Assert.Single(InspectOrderItem.FindAllByOrderId(submitted.OrderId));
            Assert.Equal(newItem.Id, afterPhoto.ItemId);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·报告：按检验单生成结构化报告（POST + GET）")]
    public void Report_Generate_ReturnsSummary()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 提交一张含不合格项的检验单（Reject）
            var submit = new InspectionOrderSubmitDto
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = "RC-RP", RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory, SampleCountVisual = 1, SampleCountDimension = 0, SampleCountFunction = 0,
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
            var orderCtrl = new InspectionOrderController();
            var post = Assert.IsType<OkObjectResult>(orderCtrl.Post(submit).Result);
            var orderId = Assert.IsType<OrderSubmitResultDto>(post.Value).OrderId;

            var ctrl = new ReportController();
            var action = ctrl.Post(new ReportRequestDto { OrderId = orderId });
            var ok = Assert.IsType<OkObjectResult>(action.Result);
            var report = Assert.IsType<InspectionReportDto>(ok.Value);

            Assert.Equal(orderId, report.OrderId);
            Assert.Equal("Reject", report.Disposition);
            Assert.Equal(1, report.ItemCount);
            Assert.Equal(1, report.FailItemCount);
            Assert.Single(report.Items);
            Assert.Equal(1, report.Items[0].FailCount);
            Assert.Equal(InspectionJudger.Fail, report.Items[0].ItemResult);

            // GET 同结果
            var getAction = ctrl.Get(orderId);
            var getOk = Assert.IsType<OkObjectResult>(getAction.Result);
            var getReport = Assert.IsType<InspectionReportDto>(getOk.Value);
            Assert.Equal(report.OrderNo, getReport.OrderNo);

            // 不存在返回 404
            Assert.IsType<NotFoundObjectResult>(ctrl.Get(99999).Result);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·检验单详情：还原提交内容（含逐项/逐件），供续录回填")]
    public void InspectionOrder_GetById_RestoresSubmitDto()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = new InspectionOrderSubmitDto
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = "RC-DTL", RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory, SampleCountVisual = 1, SampleCountDimension = 2, SampleCountFunction = 0,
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
                    },
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "D001", ItemName = "长度", Category = InspectionJudger.CategoryDimension,
                        Source = SamplingService.SourceCustom, UpperLimit = 50.10m, LowerLimit = 49.90m,
                        DecimalPlaces = 2, IncludeUpper = true, IncludeLower = true, Ac = 0, SampleCount = 2,
                        Pieces = new List<PieceValueDto>
                        {
                            new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = 50.00m },
                            new PieceValueDto { PieceNo = 2, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = 51.00m }
                        }
                    }
                }
            };

            var ctrl = new InspectionOrderController();
            var draft = Assert.IsType<OkObjectResult>(ctrl.Draft(dto).Result);
            var orderId = Assert.IsType<DraftResultDto>(draft.Value).OrderId;

            // 详情还原
            var act = ctrl.GetById(orderId);
            var ok = Assert.IsType<OkObjectResult>(act.Result);
            var restored = Assert.IsType<InspectionOrderSubmitDto>(ok.Value);

            Assert.Equal("M001", restored.ItemCode);
            Assert.Equal(SamplingService.ModeCategory, restored.SampleMode);
            Assert.Equal(2, restored.SampleCountDimension);
            Assert.Equal(2, restored.Items.Count);

            var dim = restored.Items.Find(i => i.Category == "Dimension");
            Assert.NotNull(dim);
            Assert.Equal(2, dim.Pieces.Count);
            Assert.Contains(dim.Pieces, p => p.MeasureValue == 51.00m && p.PieceNo == 2);
            // 数值型逐件 PassFail 归一为 Pass（有值）；视觉型保留录入的 Fail
            var vis = restored.Items.Find(i => i.Category == "Visual");
            Assert.Equal(InspectionJudger.Fail, vis.Pieces[0].PassFail);

            // 不存在返回 404
            Assert.IsType<NotFoundObjectResult>(ctrl.GetById(99999).Result);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·草稿删除：仅 Draft 可删，已提交返回 409")]
    public void InspectionOrder_DeleteDraft_OnlyDraft_ThenConflictForSubmitted()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var ctrl = new InspectionOrderController();
            var draftDto = new InspectionOrderSubmitDto
            {
                ItemCode = "M001", RCNumber = "RC-DEL", RCLineNo = 1,
                SampleMode = SamplingService.ModeUnified,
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
            var draft = Assert.IsType<OkObjectResult>(ctrl.Draft(draftDto).Result);
            var orderId = Assert.IsType<DraftResultDto>(draft.Value).OrderId;

            // 删除草稿 → 200，详情随即 404
            Assert.IsType<OkObjectResult>(ctrl.Delete(orderId));
            Assert.IsType<NotFoundObjectResult>(ctrl.GetById(orderId).Result);

            // 已提交的检验单删除 → 409
            var submitted = Assert.IsType<OkObjectResult>(ctrl.Post(draftDto).Result);
            var submittedId = Assert.IsType<OrderSubmitResultDto>(submitted.Value).OrderId;
            Assert.IsType<ConflictObjectResult>(ctrl.Delete(submittedId));
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·报告发送：生成回执（SentAt 非空），缺失单返回 404")]
    public void Report_Send_ReturnsReceipt()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var submit = new InspectionOrderSubmitDto
            {
                ItemCode = "M001", SupplierCode = "S001", RCNumber = "RC-SND", RCLineNo = 1,
                SampleMode = SamplingService.ModeCategory, SampleCountVisual = 1, SampleCountDimension = 0, SampleCountFunction = 0,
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
            var orderCtrl = new InspectionOrderController();
            var post = Assert.IsType<OkObjectResult>(orderCtrl.Post(submit).Result);
            var orderId = Assert.IsType<OrderSubmitResultDto>(post.Value).OrderId;

            var ctrl = new ReportController();
            var send = Assert.IsType<OkObjectResult>(ctrl.Send(new ReportSendRequestDto { OrderId = orderId, Receiver = "QC经理", Channel = "Screen" }).Result);
            var res = Assert.IsType<ReportSendResultDto>(send.Value);
            Assert.Equal(orderId, res.OrderId);
            Assert.False(String.IsNullOrEmpty(res.SentAt));
            Assert.Equal("Screen", res.Channel);
            Assert.NotNull(res.Report);
            Assert.Equal("Reject", res.Report.Disposition);

            // 缺失单 → 404
            Assert.IsType<NotFoundObjectResult>(ctrl.Send(new ReportSendRequestDto { OrderId = 99999 }).Result);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    /// <summary>提交一张合格检验单（用于查询测试）。</summary>
    private static void SubmitPassing(InspectionOrderController ctrl, String itemCode, String rc, String supplier)
    {
        var dto = new InspectionOrderSubmitDto
        {
            ItemCode = itemCode, SupplierCode = supplier, RCNumber = rc, RCLineNo = 1,
            SampleMode = SamplingService.ModeUnified,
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
        Assert.IsType<OkObjectResult>(ctrl.Post(dto).Result);
    }

    #endregion

    #region 方案版本由料号三槽位锁定（分类模板指针语义）

    [Fact(DisplayName = "API·手工录入提交：方案快照按料号锁定的版本写入检验单")]
    public void InspectionOrder_Post_StampsPlanVersionByItem()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 同编码两个版本都已发布，但料号指针仍停在 v1：提交应落 v1，不漂移到 v2
            var item = new ItemMaster { ItemCode = "M-LOCK", ItemName = "锁版本物料", Enable = true };
            item.Insert();
            var v1 = new InspectPlan { PlanCode = "P-LOCK", Version = 1, Status = "Published", IsDefault = true };
            v1.Insert();
            var v2 = new InspectPlan { PlanCode = "P-LOCK", Version = 2, Status = "Published" };
            v2.Insert();
            item.DefaultVisualPlanId = v1.Id;
            item.Update();

            var dto = BuildMinimalDto("RC-PLAN-1");
            dto.ItemCode = "M-LOCK";

            var ok = Assert.IsType<OkObjectResult>(new InspectionOrderController().Post(dto).Result);
            Assert.IsType<OrderSubmitResultDto>(ok.Value);

            var order = Assert.Single(InspectionOrder.FindAll());
            Assert.Equal(v1.Id, order.PlanId);
            Assert.Equal(1, order.PlanVersion);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·手工录入提交：料号未配方案时仍可提交，方案快照留 0")]
    public void InspectionOrder_Post_NoPlan_StillSubmits()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            // 未配默认方案是合法分支（前端允许手工添加检验项），提交不能因此被拦
            new ItemMaster { ItemCode = "M-NOPLAN", ItemName = "无方案物料", Enable = true }.Insert();

            var dto = BuildMinimalDto("RC-PLAN-2");
            dto.ItemCode = "M-NOPLAN";

            var ok = Assert.IsType<OkObjectResult>(new InspectionOrderController().Post(dto).Result);
            Assert.IsType<OrderSubmitResultDto>(ok.Value);

            var order = Assert.Single(InspectionOrder.FindAll());
            Assert.Equal(0, order.PlanId);
            Assert.Equal(0, order.PlanVersion);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    [Fact(DisplayName = "API·测值来源：默认填/人工录分别落库、未录不标；详情回填把未录还原成空")]
    public void InspectionOrder_ValueSource_PersistedAndRefilled()
    {
        var dbPath = TestDb.NewDb();
        try
        {
            var dto = new InspectionOrderSubmitDto
            {
                ItemCode = "M001", RCNumber = "RC-SRC", RCLineNo = 1,
                SampleMode = SamplingService.ModeUnified,
                SampleCountDimension = 3,
                Items = new List<OrderItemSubmitDto>
                {
                    new OrderItemSubmitDto
                    {
                        InspectItemCode = "D1", ItemName = "孔径", Category = InspectionJudger.CategoryDimension,
                        Source = SamplingService.SourceFromPlan, SampleCount = 3, Ac = 0,
                        StdValue = 50m, UpperLimit = 50.10m, LowerLimit = 49.90m, Unit = "mm",
                        DecimalPlaces = 2, IncludeUpper = true, IncludeLower = true,
                        Pieces = new List<PieceValueDto>
                        {
                            // 默认填标准值（未改动）
                            new PieceValueDto { PieceNo = 1, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = 50m, PassFail = InspectionJudger.Pass, ValueSource = MeasureValueSource.Default },
                            // 人工改过
                            new PieceValueDto { PieceNo = 2, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = 50.05m, PassFail = InspectionJudger.Pass, ValueSource = MeasureValueSource.Manual },
                            // 未录：无值 + None，来源必须留空
                            new PieceValueDto { PieceNo = 3, ValueType = InspectionJudger.ValueTypeNumeric, MeasureValue = null, PassFail = InspectionJudger.None }
                        }
                    }
                }
            };

            var ctrl = new InspectionOrderController();
            var ok = Assert.IsType<OkObjectResult>(ctrl.Post(dto).Result);
            var submitted = Assert.IsType<OrderSubmitResultDto>(ok.Value);

            var item = Assert.Single(InspectOrderItem.Finder.FindAllByOrderId(submitted.OrderId));
            var recs = InspectRecord.FindAll(InspectRecord.Col.ItemId == item.Id).OrderBy(r => r.PieceNo).ToList();
            Assert.Equal(3, recs.Count);
            Assert.Equal(MeasureValueSource.Default, recs[0].ValueSource);
            Assert.Equal(MeasureValueSource.Manual, recs[1].ValueSource);
            Assert.Null(recs[2].ValueSource);
            Assert.Equal(InspectionJudger.None, recs[2].PassFail);

            // 回填：未录件（库里 MeasureValue=0 + None）必须还原成 null，
            // 否则「继续检验」会显示 0 并按超差标红（2026-12-11 修）
            var detail = Assert.IsType<OkObjectResult>(ctrl.GetById(submitted.OrderId).Result);
            var back = Assert.IsType<InspectionOrderSubmitDto>(detail.Value);
            var pieces = back.Items[0].Pieces.OrderBy(p => p.PieceNo).ToList();
            Assert.Equal(MeasureValueSource.Default, pieces[0].ValueSource);
            Assert.Equal(50m, pieces[0].MeasureValue);
            Assert.Equal(MeasureValueSource.Manual, pieces[1].ValueSource);
            Assert.Null(pieces[2].MeasureValue);
            Assert.Null(pieces[2].ValueSource);
        }
        finally
        {
            TestDb.Cleanup(dbPath);
        }
    }

    #endregion
}
