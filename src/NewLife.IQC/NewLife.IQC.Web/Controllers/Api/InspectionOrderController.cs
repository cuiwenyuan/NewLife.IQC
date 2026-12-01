using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using XCode;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Reporting;

using NewLife.Cube;
using NewLife.IQC.Web.Security;
using XCode.Membership;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 检验单提交与判定接口（系统核心入口，对应 Doc/04 端点 <c>POST /api/inspection-order</c>）。
/// </summary>
/// <remarks>
/// 接收前端动态配置的检验项与逐件实测值，构造检验单/检验项/逐件记录，
/// 运行 <see cref="InspectionJudger"/> 三级判定（L1→L2→L3）并落库，返回判定结果。
/// 全程包裹于数据库事务，保证跨实体一致。所有写入均经 <see cref="InspectionJudger"/> 单一事实源，
/// 前端不计算判定（FR-04）。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/inspection-order")]
public class InspectionOrderController : ControllerBase
{
    /// <summary>生产批号长度上限（与 <c>InspectionOrder.ProductionBatchNo</c> 列宽一致）。</summary>
    private const Int32 MaxProductionBatchNoLength = 50;
    private const Int32 MaxSampleCount = 10;

    /// <summary>台账导出单次上限：xlsx 在内存里生成，必须限量防止大请求打满进程内存。</summary>
    private const Int32 MaxLedgerExportRows = 5000;

    private const String DispAccept = "Accept";
    private const String DispReject = "Reject";
    private const String DispConcession = "Concession";

    /// <summary>
    /// 提交检验单（含逐件值），服务端运行判定并落库。
    /// 带 <see cref="InspectionOrderSubmitDto.UpdateOrderId"/> 时对已有 Pending/InProgress 单就地提交，
    /// 用于查询页「继续检验」（预建单已占用 RC 行，不能新建）。
    /// </summary>
    /// <param name="dto">检验单提交内容（检验项 + 逐件网格，可带继续检验的原单 Id）。</param>
    /// <returns>判定结果（单项 + 整批）；入参缺失返回 400。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.SubmitOrder)]
    public ActionResult<OrderSubmitResultDto> Post([FromBody] InspectionOrderSubmitDto dto)
    {
        if (dto == null || dto.Items == null || dto.Items.Count == 0)
            return BadRequest(new ApiError { Code = 400, Message = "至少包含一个检验项" });

        // RC 号必填：收货单号是检验单的业务主键之一（唯一索引 RCNumber+RCLineNo+InspectCount）。
        // 空值曾穿透到数据库撞唯一键报 500（空 RC 单天生只能存在一张），此处提前拦截为 400。
        if (String.IsNullOrWhiteSpace(dto.RCNumber))
            return BadRequest(new ApiError { Code = 400, Message = "收货单号 RC 不能为空" });

        // 生产批号列宽 nvarchar(50)：超长会被数据库截断或报错（落成 500），提前拦成可读的 400
        if (!String.IsNullOrWhiteSpace(dto.ProductionBatchNo) && dto.ProductionBatchNo.Trim().Length > MaxProductionBatchNoLength)
            return BadRequest(new ApiError { Code = 400, Message = $"生产批号最多 {MaxProductionBatchNoLength} 个字符" });

        // 缺陷类型编码长度前置校验：列宽 nvarchar(50)，超长到数据库会被截断或报错（落成 500）。
        var longDefectCode = dto.Items
            .Where(i => i.Pieces != null)
            .SelectMany(i => i.Pieces)
            .Select(p => p.DefectCode?.Trim())
            .FirstOrDefault(c => !String.IsNullOrEmpty(c) && c.Length > 50);
        if (longDefectCode != null)
            return BadRequest(new ApiError { Code = 400, Message = $"缺陷类型编码最多 50 个字符：{longDefectCode}" });

        // 继续检验：对已存在的 Pending/InProgress 单就地提交，不新建、不删旧单。
        // 这类单由收货单/复检服务预建，已占用 RC 行；新建会撞唯一索引并留下孤儿单。
        InspectionOrder existingOrder = null;
        if (dto.UpdateOrderId is > 0)
        {
            existingOrder = InspectionOrder.FindById(dto.UpdateOrderId.Value);
            if (existingOrder == null)
                return NotFound(new ApiError { Code = 404, Message = $"检验单 {dto.UpdateOrderId} 不存在" });
            // Draft 也允许就地提交：录入阶段存草稿后即可上传缺陷照片（照片按 OrderId 关联），
            // 若仍走「删草稿 + 新建单」会让照片变成孤儿。就地提交保留单号与照片关联。
            if (existingOrder.Status != "Pending" && existingOrder.Status != "InProgress" && existingOrder.Status != "Draft")
                return Conflict(new ApiError
                {
                    Code = 409,
                    Message = $"检验单 {existingOrder.OrderNo} 已是 {existingOrder.Status} 状态，不能继续提交"
                });

            // 就地提交不允许把 RC 行改成另一张单占用的行
            var taken = InspectionOrder.FindByRCAndLine(dto.RCNumber.Trim(), dto.RCLineNo, existingOrder.InspectCount);
            if (taken != null && taken.Id != existingOrder.Id)
                return Conflict(new ApiError
                {
                    Code = 409,
                    Message = $"收货单 {dto.RCNumber} 第 {dto.RCLineNo} 行已存在检验单 {taken.OrderNo}，如需重检请走复检流程"
                });
        }
        else
        {
            // 重复提交前置校验：同一 RC 行同一检验次序只能有一张检验单
            // （数据库有唯一约束 RCNumber+RCLineNo+InspectCount，此处提前拦截给出可读提示，避免落到 500）
            var exists = InspectionOrder.FindByRCAndLine(dto.RCNumber.Trim(), dto.RCLineNo, 0);
            if (exists != null)
                return Conflict(new ApiError
                {
                    Code = 409,
                    Message = $"收货单 {dto.RCNumber} 第 {dto.RCLineNo} 行已存在检验单 {exists.OrderNo}，如需重检请走复检流程"
                });
        }

        // 继续检验路径的「改前快照」：新建单没有改前状态，保持空（创建事实由审计列表达）
        IDictionary<String, String> beforeChange = null;

        var dal = InspectionOrder.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            InspectionOrder order;
            // 就地提交会重建检验项（ItemId 变化）。草稿阶段已上传的缺陷照片按 ItemId 关联，
            // 子表删重建前先记下「检验项名称 → 照片」，SaveItemsAndRecords 后按名称重挂新 ItemId。
            Dictionary<String, List<DefectPhoto>> photosByItem = null;
            if (existingOrder != null)
            {
                // 保留原单号/创建时间/检验次序，仅覆盖业务字段并重建子表
                order = existingOrder;
                // 继续检验会改业务字段（料号/供应商/RC/方案快照），改前留快照，提交后 diff
                beforeChange = ChangeLogService.Snapshot(order, ChangeLogService.ObjectInspectionOrder);
                photosByItem = DefectPhoto.FindAll(DefectPhoto._.OrderId == order.Id).ToList()
                    .GroupBy(p => InspectOrderItem.FindById(p.ItemId)?.ItemName ?? String.Empty)
                    .ToDictionary(g => g.Key, g => g.ToList());
                ApplyOrderFields(order, dto);
                order.Update();
                RemoveChildren(order.Id);
            }
            else
            {
                order = CreateOrder(dto);
                order.Insert();
            }

            var saved = SaveItemsAndRecords(order, dto);

            // 重建子表后把草稿阶段上传的照片重挂到新检验项；FilePath 保留原值（取图按路径，不受影响）
            if (photosByItem != null && photosByItem.Count > 0)
            {
                var newItems = InspectOrderItem.FindAllByOrderId(order.Id).ToList();
                foreach (var pair in photosByItem)
                {
                    var newItem = newItems.FirstOrDefault(i => i.ItemName == pair.Key);
                    if (newItem == null) continue;
                    foreach (var photo in pair.Value)
                    {
                        photo.ItemId = newItem.Id;
                        photo.Update();
                    }
                }
            }

            // L2 单项判定（含 N/A 不计入分母、未录默认合格）
            var l2 = new List<InspectionJudger.ItemL2Result>();
            var itemResults = new List<ItemResultDto>();
            foreach (var (oi, records) in saved)
            {
                var itemResult = InspectionJudger.JudgeItem(records, oi, InspectionJudger.NoValueJudgment.Pass);
                oi.ItemResult = itemResult;
                oi.Update();

                l2.Add(new InspectionJudger.ItemL2Result
                {
                    ItemResult = itemResult,
                    IsKeyItem = oi.IsKeyItem,
                    ForbidConcession = oi.ForbidConcession
                });
                itemResults.Add(new ItemResultDto
                {
                    InspectItemCode = oi.InspectItemCode,
                    ItemName = oi.ItemName,
                    ItemResult = itemResult
                });
            }

            // L3 整批判定（关键项一票否决 + 禁止让步）
            var batch = InspectionJudger.JudgeBatch(l2);
            order.Disposition = batch.Disposition;
            order.Status = "Review";  // 判定完成、待人工审核/处置（FR-06/FR-07）；审核端点锁定后转 Completed
            order.SubmitTime = DateTime.Now;
            order.Update();

            // 与业务写入同事务：日志跟着回滚，不会出现「单没提交但日志说有变更」
            if (beforeChange != null)
                new ChangeLogService().Diff(ChangeLogService.ObjectInspectionOrder, order.Id.ToString(), beforeChange, order);

            dal.Commit();

            return Ok(new OrderSubmitResultDto
            {
                OrderId = order.Id,
                OrderNo = order.OrderNo,
                Disposition = batch.Disposition,
                ForbidConcession = batch.ForbidConcession,
                HasKeyItemFail = batch.HasKeyItemFail,
                Items = itemResults
            });
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }

    /// <summary>
    /// 中途存草稿（POST /api/inspection-order/draft）：保存检验单/项/逐件记录，但跳过三级判定，
    /// 状态置 Draft，供后续续录/提交。新建草稿同样校验 RC 行唯一性——数据库有唯一索引
    /// (RCNumber,RCLineNo,InspectCount)，不提前拦截会让重复草稿插入落到 500；命中时给 409 可读提示。
    /// </summary>
    /// <param name="dto">
    /// 与提交相同的检验单内容。续录场景须带 <see cref="InspectionOrderSubmitDto.DraftId"/>，
    /// 服务端据此**就地更新**原草稿；不带动新建一张草稿。
    /// </param>
    /// <returns>草稿结果（OrderId/OrderNo/Status）；草稿不存在 404；已提交不可改回草稿 / RC 行被占用 409。</returns>
    [HttpPost("draft")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<DraftResultDto> Draft([FromBody] InspectionOrderSubmitDto dto)
    {
        if (dto == null || dto.Items == null || dto.Items.Count == 0)
            return BadRequest(new ApiError { Code = 400, Message = "至少包含一个检验项" });

        // RC 号必填（与 Post 端点一致）：草稿同样走 CreateOrder → Insert，
        // 空 RC 会撞唯一索引 (RCNumber,RCLineNo,InspectCount)，提前拦截为 400。
        if (String.IsNullOrWhiteSpace(dto.RCNumber))
            return BadRequest(new ApiError { Code = 400, Message = "收货单号 RC 不能为空" });

        // 生产批号列宽 nvarchar(50)：超长会被数据库截断或报错（落成 500），提前拦成可读的 400
        if (!String.IsNullOrWhiteSpace(dto.ProductionBatchNo) && dto.ProductionBatchNo.Trim().Length > MaxProductionBatchNoLength)
            return BadRequest(new ApiError { Code = 400, Message = $"生产批号最多 {MaxProductionBatchNoLength} 个字符" });

        // 续录更新：校验放在事务外，避免 BeginTransaction 后 return 留下悬挂事务
        InspectionOrder existing = null;
        if (dto.DraftId is > 0)
        {
            existing = InspectionOrder.FindById(dto.DraftId.Value);
            if (existing == null)
                return NotFound(new ApiError { Code = 404, Message = $"草稿 {dto.DraftId} 不存在" });
            if (existing.Status != "Draft")
                return Conflict(new ApiError
                {
                    Code = 409,
                    Message = $"检验单 {existing.OrderNo} 已是 {existing.Status} 状态，不能改回草稿；如需继续录入请新建检验单"
                });
        }

        // 新建草稿同样要查重（与 Post 端点同口径）：数据库唯一索引
        // IU_IQC_InspectionOrder_RCNumber_RCLineNo_InspectCount 不允许同 RC 行同检验次数有两张单，
        // 不提前拦截就会在 Insert 阶段抛异常、被过滤器打成 500。
        // 必须放在 BeginTransaction 之前，避免提前 return 留下悬挂事务。
        if (existing == null)
        {
            var taken = InspectionOrder.FindByRCAndLine(dto.RCNumber.Trim(), dto.RCLineNo, 0);
            if (taken != null)
            {
                var message = taken.Status == "Draft"
                    ? $"收货单 {dto.RCNumber} 第 {dto.RCLineNo} 行已有草稿 {taken.OrderNo}，请到「检验查询」继续录入（续录会就地更新原草稿）"
                    : $"收货单 {dto.RCNumber} 第 {dto.RCLineNo} 行已存在检验单 {taken.OrderNo}，如需重检请走复检流程";
                return Conflict(new ApiError { Code = 409, Message = message });
            }
        }

        var dal = InspectionOrder.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            InspectionOrder order;
            if (existing != null)
            {
                // 就地更新：保留原单号与创建时间，清空子表后按新内容重建。
                // 这样不会插入第二条同 RC 行的单据，也就不会撞唯一索引。
                order = existing;
                ApplyOrderFields(order, dto);
                order.Update();
                RemoveChildren(order.Id);
            }
            else
            {
                order = CreateOrder(dto);
                order.Status = "Draft";
                order.Insert();
            }

            SaveItemsAndRecords(order, dto); // 仅落库，不判定

            dal.Commit();
            return Ok(new DraftResultDto
            {
                OrderId = order.Id,
                OrderNo = order.OrderNo,
                Status = order.Status
            });
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }

    /// <summary>
    /// 把提交内容中的业务字段写入检验单实体（新建草稿与续录更新共用）。
    /// 单号、状态、创建时间由调用方决定，此处不覆盖。
    /// </summary>
    private static void ApplyOrderFields(InspectionOrder order, InspectionOrderSubmitDto dto)
    {
        var clamped = SamplingService.ResolveSampleCounts(
            dto.SampleMode, 0, dto.SampleCountVisual, dto.SampleCountDimension, dto.SampleCountFunction, MaxSampleCount);

        order.RCNumber = dto.RCNumber?.Trim();
        order.RCLineNo = dto.RCLineNo;
        order.ItemCode = dto.ItemCode;
        order.SupplierCode = dto.SupplierCode;
        // 生产批号可为空（ERP 未下发 + 检验员没填），有值才覆盖：
        // 续录时前端未带该字段的话不能把原值抹掉（与 PlanId 的处理同理）。
        if (!String.IsNullOrWhiteSpace(dto.ProductionBatchNo)) order.ProductionBatchNo = dto.ProductionBatchNo.Trim();
        order.SampleMode = dto.SampleMode;
        order.SampleCountVisual = clamped.Visual;
        order.SampleCountDimension = clamped.Dimension;
        order.SampleCountFunction = clamped.Function;

        // 分类模板快照：手工录入没有收货单行做载体，三份模板的版本在此补齐，否则报告与追溯拿不到版本号。
        // 查不到可用方案时保留 order 原值不清零——「未配置方案、手工添加检验项」是合法分支，
        // 收货单预建单（已带 PlanId）继续检验时也不能被抹掉。
        try
        {
            var plans = new PlanResolveService().FindEffectivePlans(dto.ItemCode);
            var primary = plans.Primary;
            order.PlanId = primary.Id;
            order.PlanVersion = primary.Version;
            order.VisualPlanId = plans.Visual?.Id ?? 0;
            order.FunctionPlanId = plans.Function?.Id ?? 0;
            order.DimensionPlanId = plans.Dimension?.Id ?? 0;
        }
        catch (IqcBusinessException)
        {
            // 未配置或不可用：保留原值，由前端继续走「手工添加检验项」路径
        }
    }

    /// <summary>
    /// 级联删除检验单的子表记录（检验项 + 逐件记录 + 不合格描述），供草稿更新与草稿删除共用。
    /// 不合格描述有唯一索引 (OrderId,ItemId,PieceNo)，续录必须先清旧再重建。
    /// </summary>
    private static void RemoveChildren(Int32 orderId)
    {
        foreach (var d in DefectRecord.FindAll(DefectRecord._.OrderId == orderId)) d.Delete();

        var items = InspectOrderItem.FindAllByOrderId(orderId);
        foreach (var oi in items)
        {
            var recs = InspectRecord.FindAllByItemId(oi.Id);
            foreach (var r in recs) r.Delete();
            oi.Delete();
        }
    }

    /// <summary>
    /// 构造检验单实体（不含判定相关状态）：生成单号、钳制件数、写入快照字段。
    /// </summary>
    private static InspectionOrder CreateOrder(InspectionOrderSubmitDto dto)
    {
        var order = new InspectionOrder
        {
            OrderNo = SamplingService.GenerateOrderNo(),
            Status = "InProgress",
            Disposition = "Pending",
            IsLocked = false
        };
        ApplyOrderFields(order, dto);
        return order;
    }

    /// <summary>
    /// 落库检验项与逐件记录（Post 与 Draft 共用）；返回每项及其逐件记录，供 Post 判定。
    /// 设计决策 D-01：录入状态由 MeasureValue 是否有值决定（见 Doc/07）。
    /// </summary>
    private static List<(InspectOrderItem oi, List<InspectRecord> records)> SaveItemsAndRecords(
        InspectionOrder order, InspectionOrderSubmitDto dto)
    {
        var saved = new List<(InspectOrderItem, List<InspectRecord>)>();
        foreach (var itemDto in dto.Items)
        {
            var oi = new InspectOrderItem
            {
                OrderId = order.Id,
                InspectItemCode = itemDto.InspectItemCode,
                ItemName = itemDto.ItemName,
                Category = itemDto.Category,
                Source = itemDto.Source,
                Equipment = itemDto.Equipment,
                StdValue = itemDto.StdValue ?? 0m,
                UpperLimit = itemDto.UpperLimit ?? 0m,
                LowerLimit = itemDto.LowerLimit ?? 0m,
                Unit = itemDto.Unit,
                DecimalPlaces = itemDto.DecimalPlaces,
                IncludeUpper = itemDto.IncludeUpper,
                IncludeLower = itemDto.IncludeLower,
                Ac = itemDto.Ac,
                IsKeyItem = itemDto.IsKeyItem,
                ForbidConcession = itemDto.ForbidConcession,
                DefaultSampleCount = itemDto.DefaultSampleCount,
                ReferenceValue = itemDto.ReferenceValue,
                // 关键项依据随单据快照落库（方案改版不影响已完成判定的依据追溯）
                Basis = itemDto.Basis?.Trim(),
                SampleCount = itemDto.SampleCount,
                ItemResult = InspectionJudger.Pending,
                OrderNo = 0
            };
            oi.Insert();

            var records = new List<InspectRecord>();
            foreach (var p in itemDto.Pieces)
            {
                // 契约词表双语兼容（英文 Category/ValueType 与内部中文均可），归一化为内部中文常量
                var vt = NormalizeValueType(p.ValueType);
                var rec = new InspectRecord
                {
                    OrderId = order.Id,
                    ItemId = oi.Id,
                    PieceNo = p.PieceNo,
                    ValueType = vt,
                    MeasureValue = p.MeasureValue ?? 0m,
                    IsNa = p.IsNa
                };

                // 设计决策 D-01：逐件 N/A → NA；目视/性能型直接采用录入切换判定；数值型有值 → Pass（已录入标记），无值 → None（未录）。
                if (p.IsNa)
                    rec.PassFail = InspectionJudger.NA;
                else if (vt == InspectionJudger.ValueTypeVisual || vt == InspectionJudger.ValueTypeFunction)
                    rec.PassFail = p.PassFail;
                else
                    rec.PassFail = p.MeasureValue.HasValue ? InspectionJudger.Pass : InspectionJudger.None;

                rec.Insert();
                records.Add(rec);

                // 缺陷类型编码 + 不合格描述同落一条 DefectRecord（唯一索引 OrderId+ItemId+PieceNo）。
                // 两者都可不填：现场有时只能写字、有时只在下拉里选一个类型；任一有值即落库。
                // 草稿续录由 RemoveChildren 先清旧描述再重建，不会撞唯一键。
                var defectCode = p.DefectCode?.Trim();
                var description = p.Description?.Trim();
                if (!String.IsNullOrEmpty(defectCode) || !String.IsNullOrEmpty(description))
                    new DefectRecord
                    {
                        OrderId = order.Id,
                        ItemId = oi.Id,
                        PieceNo = p.PieceNo,
                        DefectCode = defectCode,
                        Description = description
                    }.Insert();
            }
            saved.Add((oi, records));
        }
        return saved;
    }

    /// <summary>
    /// 检验单查询（GET /api/inspection-order）：四维筛选（物料/供应商/日期/处置）+ 分页，按创建时间倒序。
    /// </summary>
    /// <param name="q">筛选与分页条件。</param>
    /// <returns>分页结果。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult<PagedResult<InspectionOrderListItemDto>> Get([FromQuery] InspectionOrderQueryDto q)
    {
        q ??= new InspectionOrderQueryDto();

        var pageIndex = q.PageIndex < 1 ? 1 : q.PageIndex;
        var pageSize = q.PageSize < 1 ? 20 : Math.Min(q.PageSize, 200);

        var paged = InspectionOrder.Search(q.ItemCode, q.SupplierCode, q.Disposition,
            q.DateFrom, q.DateTo, pageIndex, pageSize, out var total, q.Status, q.ProductionBatchNo);
        var items = paged.Select(o => new InspectionOrderListItemDto
                        {
                            Id = o.Id,
                            OrderNo = o.OrderNo,
                            ItemCode = o.ItemCode,
                            SupplierCode = o.SupplierCode,
                            ProductionBatchNo = o.ProductionBatchNo,
                            Status = o.Status,
                            Disposition = o.Disposition,
                            IsLocked = o.IsLocked,
                            InspectCount = o.InspectCount,
                            OriginalOrderNo = o.OriginalOrderNo,
                            CreateUserName = o.CreateUserName,
                            CreateTime = o.CreateTime,
                            UpdateUserName = o.UpdateUserName,
                            UpdateTime = o.UpdateTime,
                            SubmitTime = o.SubmitTime == default ? null : o.SubmitTime
                        }).ToList();

        var result = new PagedResult<InspectionOrderListItemDto>
        {
            Total = total,
            PageIndex = pageIndex,
            PageSize = pageSize,
            TotalPages = (Int32)Math.Ceiling((Double)total / pageSize),
            Items = items
        };
        return Ok(result);
    }

    /// <summary>
    /// 检验台账导出（GET /api/inspection-order/export）：按与列表查询**完全相同**的筛选条件
    /// 导出一张 xlsx 台账，供内部二次筛选与趋势分析（不是报告交付件，没有水印与签核）。
    /// </summary>
    /// <param name="q">与 <see cref="Get(InspectionOrderQueryDto)"/> 相同的筛选条件；分页参数被忽略。</param>
    /// <returns>xlsx 文件；无匹配 404，超过 5000 行 400。</returns>
    /// <remarks>
    /// 用 <see cref="InspectionOrder.SearchForExport"/> 只取有限行（总数另由 FindCount 算），
    /// 不能复用列表的 <see cref="InspectionOrder.Search"/> —— 后者为兼容 XCode/SQLite 的分页坑会先取回整张表。
    /// </remarks>
    [HttpGet("export")]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult ExportLedger([FromQuery] InspectionOrderQueryDto q) => ExportLedgerCore(q, MaxLedgerExportRows);

    /// <summary>
    /// 台账导出的可测核心：把行数上限作为参数传入，单测用小上限即可覆盖 400 分支，
    /// 不必真的造 5001 行。<see cref="NonActionAttribute"/> 保证 MVC 不会把它注册成路由。
    /// </summary>
    [NonAction]
    public ActionResult ExportLedgerCore(InspectionOrderQueryDto q, Int32 maxRows)
    {
        q ??= new InspectionOrderQueryDto();

        var list = InspectionOrder.SearchForExport(q.ItemCode, q.SupplierCode, q.Disposition,
            q.DateFrom, q.DateTo, q.Status, maxRows, out var total, q.ProductionBatchNo);

        if (total == 0)
            return NotFound(new ApiError { Code = 404, Message = "没有符合当前筛选条件的检验单" });
        if (total > maxRows)
            return BadRequest(new ApiError
            {
                Code = 400,
                Message = $"筛选结果共 {total} 条，超过单次上限 {maxRows} 条，请缩小日期或筛选范围后重试"
            });

        var bytes = InspectionLedgerExporter.Build(list);
        var name = $"IQC-检验台账-{DateTime.Now:yyyyMMddHHmmss}.xlsx";
        return File(bytes, ReportFormatKind.ContentType(ReportFormatKind.Excel), name);
    }

    /// <summary>
    /// 检验单详情（GET /api/inspection-order/{id}）：还原完整提交内容（含检验项与逐件网格），
    /// 供前端「载入草稿续录」回填（Doc/09 决策；FR-续录）。不存在返回 404。
    /// </summary>
    /// <param name="id">检验单 Id。</param>
    /// <returns>可重新提交的完整表单 DTO；不存在返回 404。</returns>
    [HttpGet("{id:int}")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<InspectionOrderSubmitDto> GetById(Int32 id)
    {
        var order = InspectionOrder.FindById(id);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {id} 不存在" });
        return Ok(BuildSubmitDto(order));
    }

    /// <summary>
    /// 删除草稿（DELETE /api/inspection-order/{id}）：仅允许删除 Status=Draft 的中间态，
    /// 已提交/已处置的检验单不可删除（数据完整性）。级联删除逐件记录与检验项。
    /// </summary>
    /// <param name="id">待删除检验单 Id。</param>
    /// <returns>删除成功返回 200；不存在返回 404；非草稿状态返回 409。</returns>
    [HttpDelete("{id:int}")]
    [IqcPermission(IqcPermission.DeleteOrder)]
    public ActionResult Delete(Int32 id)
    {
        var order = InspectionOrder.FindById(id);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {id} 不存在" });
        if (order.Status != "Draft")
            return Conflict(new ApiError { Code = 409, Message = "仅草稿可删除；已提交/已处置的检验单不可删除" });

        var dal = InspectionOrder.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            RemoveChildren(order.Id);
            order.Delete();
            dal.Commit();
            return Ok(new { code = 0, message = "草稿已删除" });
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }

    /// <summary>
    /// 由检验单实体还原提交 DTO（含检验项与逐件记录），用于详情回填。
    /// </summary>
    private static InspectionOrderSubmitDto BuildSubmitDto(InspectionOrder order)
    {
        var items = InspectOrderItem.FindAllByOrderId(order.Id).OrderBy(i => i.Id).ToList();
        // 同一件只可能有一条缺陷记录（唯一索引 OrderId+ItemId+PieceNo），描述与类型都要回填，
        // 否则续录时下拉会丢值、再提交就把缺陷归类洗掉了。
        var defects = DefectRecord.FindAll(DefectRecord._.OrderId == order.Id)
            .GroupBy(d => $"{d.ItemId}#{d.PieceNo}")
            .ToDictionary(g => g.Key, g => g.First());
        var dtoItems = new List<OrderItemSubmitDto>();
        foreach (var oi in items)
        {
            var recs = InspectRecord.FindAllByItemId(oi.Id);
            dtoItems.Add(new OrderItemSubmitDto
            {
                InspectItemCode = oi.InspectItemCode,
                ItemName = oi.ItemName,
                Category = oi.Category,
                Source = oi.Source,
                Equipment = oi.Equipment,
                StdValue = oi.StdValue,
                UpperLimit = oi.UpperLimit,
                LowerLimit = oi.LowerLimit,
                Unit = oi.Unit,
                DecimalPlaces = oi.DecimalPlaces,
                IncludeUpper = oi.IncludeUpper,
                IncludeLower = oi.IncludeLower,
                Ac = oi.Ac,
                IsKeyItem = oi.IsKeyItem,
                ForbidConcession = oi.ForbidConcession,
                DefaultSampleCount = oi.DefaultSampleCount,
                ReferenceValue = oi.ReferenceValue,
                Basis = oi.Basis,
                SampleCount = oi.SampleCount,
                Pieces = recs.Select(r => new PieceValueDto
                {
                    PieceNo = r.PieceNo,
                    ValueType = r.ValueType,
                    MeasureValue = r.MeasureValue,
                    PassFail = r.PassFail,
                    IsNa = r.IsNa,
                    Description = defects.TryGetValue($"{oi.Id}#{r.PieceNo}", out var defect) ? defect.Description : null,
                    DefectCode = defects.TryGetValue($"{oi.Id}#{r.PieceNo}", out var defectCode) ? defectCode.DefectCode : null
                }).ToList()
            });
        }

        return new InspectionOrderSubmitDto
        {
            // 草稿回填 DraftId（走 draft 端点就地更新）；Pending/InProgress 回填 UpdateOrderId
            // （走 Post 端点就地提交），避免继续检验时新建重复单。
            DraftId = order.Status == "Draft" ? order.Id : (Int32?)null,
            UpdateOrderId = order.Status == "Draft" ? (Int32?)null : order.Id,
            ItemCode = order.ItemCode,
            SupplierCode = order.SupplierCode,
            RCNumber = order.RCNumber,
            RCLineNo = order.RCLineNo,
            ProductionBatchNo = order.ProductionBatchNo,
            SampleMode = order.SampleMode,
            SampleCountVisual = order.SampleCountVisual,
            SampleCountDimension = order.SampleCountDimension,
            SampleCountFunction = order.SampleCountFunction,
            Items = dtoItems
        };
    }

    /// <summary>
    /// 归一化逐件值类型：契约允许英文（Visual/Numeric/Function）或内部中文（目视/数值/性能），
    /// 统一映射为 <see cref="InspectionJudger"/> 内部中文常量，避免前端词表与存储词表强耦合（Doc/09 P0-2）。
    /// </summary>
    private static String NormalizeValueType(String valueType)
    {
        return valueType switch
        {
            InspectionJudger.CategoryVisual or InspectionJudger.ValueTypeVisual or "Visual" or "目视" => InspectionJudger.ValueTypeVisual,
            InspectionJudger.CategoryFunction or InspectionJudger.ValueTypeFunction or "Function" or "性能" => InspectionJudger.ValueTypeFunction,
            InspectionJudger.CategoryDimension or InspectionJudger.ValueTypeNumeric or "Numeric" or "Dimension" or "数值" => InspectionJudger.ValueTypeNumeric,
            _ => InspectionJudger.ValueTypeNumeric
        };
    }

    /// <summary>
    /// 提交处置/审核结论（FR-06/FR-07，独立审核动作，对应 Doc/09 决策 A）。
    /// 接收人工最终处置（接收 / 拒收 / 让步接收 + 批准人），落库并锁定检验单。
    /// 反向覆盖（拒收改接收 / 接收改拒收）不被允许，须走复检流程。
    /// </summary>
    /// <param name="id">检验单编号。</param>
    /// <param name="dto">处置请求。</param>
    /// <returns>处置结果；已锁定/不存在/非法结论返回相应状态码。</returns>
    [HttpPost("{id}/disposition")]
    [IqcPermission(IqcPermission.ReviewDisposition)]
    public ActionResult<DispositionResultDto> Review(Int32 id, [FromBody] DispositionReviewDto dto)
    {
        if (dto == null || String.IsNullOrWhiteSpace(dto.Disposition))
            return BadRequest(new ApiError { Code = 400, Message = "处置结论不能为空" });

        var order = InspectionOrder.FindById(id);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {id} 不存在" });

        if (order.IsLocked)
            return Conflict(new ApiError { Code = 409, Message = $"检验单 {order.OrderNo} 已锁定处置，如需调整请走复检流程" });

        var disp = dto.Disposition.Trim();
        if (disp != DispAccept && disp != DispReject && disp != DispConcession)
            return BadRequest(new ApiError { Code = 400, Message = "处置结论必须是 Accept / Reject / Concession 之一" });

        // 反向覆盖须走复检：拒收不可直接改为接收，接收不可直接改为拒收
        if (order.Disposition == DispReject && disp == DispAccept)
            return Conflict(new ApiError { Code = 409, Message = "判定为拒收不可直接改为接收，请走复检流程" });
        if (order.Disposition == DispAccept && disp == DispReject)
            return Conflict(new ApiError { Code = 409, Message = "判定为接收不可直接改为拒收，请走复检流程" });

        // 让步接收：批准人必填 + 让步范围必填 + 禁止让步项校验
        if (disp == DispConcession)
        {
            if (String.IsNullOrWhiteSpace(dto.Approver))
                return BadRequest(new ApiError { Code = 400, Message = "让步接收必须填写批准人" });
            // 范围是让步能被追溯和被审计的前提：哪批货、多少件，事后必须查得到
            if (String.IsNullOrWhiteSpace(dto.ConcessionScope))
                return BadRequest(new ApiError { Code = 400, Message = "让步接收必须填写让步范围（订单号 / 数量）" });
            if (dto.ConcessionScope.Trim().Length > 200)
                return BadRequest(new ApiError { Code = 400, Message = "让步范围最多 200 个字符" });
            if (dto.ExtraVerification != null && dto.ExtraVerification.Trim().Length > 200)
                return BadRequest(new ApiError { Code = 400, Message = "额外验证要求最多 200 个字符" });

            var forbidden = InspectOrderItem.FindAllForbiddenConcessionFails(order.Id, InspectionJudger.Fail);
            if (forbidden.Count > 0)
                return Conflict(new ApiError { Code = 409, Message = "存在禁止让步的强制不合格项，不可让步接收" });
        }

        // 审核是 FR-11 最需要追溯的动作：改前快照 → 改后 diff，字段级留痕
        var before = ChangeLogService.Snapshot(order, ChangeLogService.ObjectInspectionOrder);

        order.Disposition = disp;
        order.DispositionApprover = dto.Approver;
        order.DispositionDate = DateTime.Now;
        // 四个边界字段只在让步时保留；接收/拒收一律清空，避免旧值残留让人误读成「这单还在特采」
        order.ConcessionScope = disp == DispConcession ? dto.ConcessionScope?.Trim() : null;
        order.IsolationRequired = disp == DispConcession && dto.IsolationRequired;
        order.ExtraVerification = disp == DispConcession ? dto.ExtraVerification?.Trim() : null;
        order.SupplierActionRequired = disp == DispConcession && dto.SupplierActionRequired;
        order.IsLocked = true;
        order.Status = "Completed";
        order.Update();

        new ChangeLogService().Diff(ChangeLogService.ObjectInspectionOrder, order.Id.ToString(), before, order);

        return Ok(new DispositionResultDto
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            Disposition = order.Disposition,
            Approver = order.DispositionApprover,
            DispositionDate = order.DispositionDate,
            IsLocked = order.IsLocked,
            ConcessionScope = order.ConcessionScope,
            IsolationRequired = order.IsolationRequired,
            ExtraVerification = order.ExtraVerification,
            SupplierActionRequired = order.SupplierActionRequired
        });
    }

    /// <summary>
    /// 生成复检单（FR-03 / §4.3）：为已完成的检验单在同 RC Line 下创建 InspectCount+1 的新单，
    /// 检验项按原单快照复制、逐件网格重置为空，原单永久保留且不被修改。
    /// </summary>
    /// <param name="id">原检验单 Id。</param>
    /// <returns>复检单摘要（新单号、检验次数、指向的原单号）；原单未完成或已作废返回 409。</returns>
    [HttpPost("{id}/recheck")]
    [IqcPermission(IqcPermission.SubmitOrder)]
    public ActionResult<RecheckResultDto> Recheck(Int32 id)
    {
        var original = InspectionOrder.FindById(id);
        if (original == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {id} 不存在" });

        if (original.Status == "Voided")
            return Conflict(new ApiError { Code = 409, Message = "已作废的检验单不能复检" });
        if (!original.IsLocked)
            return Conflict(new ApiError { Code = 409, Message = "检验单尚未完成，请直接继续录入或提交，无需复检" });

        // 同一 RC Line 已有未完成的复检单时，禁止再开新复检，避免并行两单。
        var pending = InspectionOrder.FindAllByRCNumberAndRCLineNo(original.RCNumber, original.RCLineNo)
            .FirstOrDefault(o => !o.IsLocked && o.Status != "Voided" && o.InspectCount > original.InspectCount);
        if (pending != null)
            return Conflict(new ApiError { Code = 409, Message = $"已存在未完成的复检单 {pending.OrderNo}，请先完成后再复检" });

        // 操作人不需要在这里取：复检单的创建人/创建时间由实体 OnInsert 钩子从 AuditContext 统一留痕（Doc/14）。
        var result = new RecheckService().CreateFromOrder(id);

        return Ok(new RecheckResultDto
        {
            OrderId = result.Order.Id,
            OrderNo = result.Order.OrderNo,
            InspectCount = result.Order.InspectCount,
            OriginalOrderNo = result.Original.OrderNo
        });
    }
}
