using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Contracts;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Dtos;
using NewLife.IQC.Web.Dtos;
using NewLife.Cube;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Reporting;
using NewLife.IQC.Web.Security;
using XCode;
using XCode.Membership;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 检验单的 HTTP 入口（Doc/04 端点 <c>/api/inspection-order</c>）：提交/草稿/删除、查询/导出/详情、审核/复检。
/// </summary>
/// <remarks>
/// <para>
/// 本控制器只做「路由 + 权限 + 入参出参与 HTTP 语义」，业务编排全部下沉到服务层：
/// 写入链路在 <see cref="InspectionOrderSubmitService"/>，审核处置在 <see cref="DispositionService"/>，
/// 复检在 <see cref="RecheckService"/>，判定逻辑在 <see cref="InspectionJudger"/>
/// （单一事实源，前端不计算判定，FR-04）。
/// </para>
/// <para>
/// 服务层用 <see cref="ServiceResult{T}"/> 表达「不合法 / 不存在 / 冲突」，
/// 由 <see cref="Map{T}"/> 统一映射成 400 / 404 / 409，控制器不再散落 if-return。
/// </para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/inspection-order")]
public class InspectionOrderController : ControllerBase
{
    /// <summary>台账导出单次上限：xlsx 在内存里生成，必须限量防止大请求打满进程内存。</summary>
    private const Int32 MaxLedgerExportRows = 5000;

    #region 提交与草稿
    /// <summary>
    /// 提交检验单（含逐件值），服务端运行判定并落库。
    /// </summary>
    /// <param name="dto">
    /// 检验单提交内容（检验项 + 逐件网格）。带 <see cref="InspectionOrderSubmitDto.UpdateOrderId"/> 时
    /// 对已有 Pending/InProgress/Draft 单就地提交，用于查询页「继续检验」（预建单已占用 RC 行，不能新建）。
    /// </param>
    /// <returns>判定结果（单项 + 整批）；入参不合法 400、原单不存在 404、状态冲突 409。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.SubmitOrder)]
    public ActionResult<OrderSubmitResultDto> Post([FromBody] InspectionOrderSubmitDto dto)
        => Map(new InspectionOrderSubmitService().Submit(dto));

    /// <summary>
    /// 中途存草稿：保存检验单/项/逐件记录，但跳过三级判定，状态置 Draft，供后续续录/提交。
    /// </summary>
    /// <param name="dto">
    /// 与提交相同的检验单内容。续录场景须带 <see cref="InspectionOrderSubmitDto.DraftId"/>，
    /// 服务端据此**就地更新**原草稿；不带动新建一张草稿。
    /// </param>
    /// <returns>草稿结果（OrderId/OrderNo/Status）；草稿不存在 404；已提交不可改回草稿 / RC 行被占用 409。</returns>
    [HttpPost("draft")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<DraftResultDto> Draft([FromBody] InspectionOrderSubmitDto dto)
        => Map(new InspectionOrderSubmitService().SaveDraft(dto));

    /// <summary>
    /// 删除草稿：仅允许删除 Status=Draft 的中间态，已提交/已处置的检验单不可删除（数据完整性）。
    /// 级联删除逐件记录、检验项与不合格描述。
    /// </summary>
    /// <param name="id">待删除检验单 Id。</param>
    /// <returns>删除成功返回 200；不存在返回 404；非草稿状态返回 409。</returns>
    [HttpDelete("{id:int}")]
    [IqcPermission(IqcPermission.DeleteOrder)]
    public ActionResult Delete(Int32 id)
    {
        var result = new InspectionOrderSubmitService().DeleteDraft(id);
        if (!result.IsSuccess) return Failure(result);

        return Ok(new { code = 0, message = "草稿已删除" });
    }
    #endregion

    #region 查看与导出
    /// <summary>
    /// 检验单查询：四维筛选（物料/供应商/日期/处置）+ 分页，按创建时间倒序。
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
    /// 检验台账导出：按与列表查询**完全相同**的筛选条件导出一张 xlsx 台账，
    /// 供内部二次筛选与趋势分析（不是报告交付件，没有水印与签核）。
    /// </summary>
    /// <param name="q">与 <see cref="Get(InspectionOrderQueryDto)"/> 相同的筛选条件；分页参数被忽略。</param>
    /// <returns>xlsx 文件；无匹配 404，超过 5000 行 400。</returns>
    /// <remarks>
    /// 用 <see cref="InspectionOrder.SearchForExport"/> 只取有限行（总数另由 FindCount 算），
    /// 不能复用列表的 <c>InspectionOrder.Search</c> —— 后者为兼容 XCode/SQLite 的分页坑会先取回整张表。
    /// </remarks>
    [HttpGet("export")]
    [IqcPermission(IqcPermission.ViewReport)]
    public ActionResult ExportLedger([FromQuery] InspectionOrderQueryDto q) => ExportLedgerCore(q, MaxLedgerExportRows);

    /// <summary>
    /// 台账导出的可测核心：把行数上限作为参数传入，单测用小上限即可覆盖 400 分支，
    /// 不必真的造 5001 行。<see cref="NonActionAttribute"/> 保证 MVC 不会把它注册成路由。
    /// </summary>
    /// <param name="q">筛选条件。</param>
    /// <param name="maxRows">单次导出上限。</param>
    /// <returns>xlsx 文件；无匹配 404，超上限 400。</returns>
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
    /// 检验单详情：还原完整提交内容（含检验项与逐件网格），
    /// 供前端「载入草稿续录」回填（FR-续录）。不存在返回 404。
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
    /// 由检验单实体还原提交 DTO（含检验项与逐件记录），用于详情回填。
    /// </summary>
    /// <param name="order">检验单实体。</param>
    /// <returns>提交 DTO。</returns>
    private static InspectionOrderSubmitDto BuildSubmitDto(InspectionOrder order)
    {
        var items = InspectOrderItem.Finder.FindAllByOrderId(order.Id).OrderBy(i => i.Id).ToList();
        // 同一件只可能有一条缺陷记录（唯一索引 OrderId+ItemId+PieceNo），描述与类型都要回填，
        // 否则续录时下拉会丢值、再提交就把缺陷归类洗掉了。
        var defects = DefectRecord.Finder.FindAllByOrderId(order.Id)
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
                GaugeCode = oi.GaugeCode,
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
                    // 未录（PassFail=None）的 MeasureValue 在库里是 0（XCode 不产可空值类型），
                    // 回填时必须还原成 null，否则续录/继续检验会显示 0，还会被判成超差标红。
                    MeasureValue = r.PassFail == InspectionJudger.None ? (Decimal?)null : r.MeasureValue,
                    PassFail = r.PassFail,
                    IsNa = r.IsNa,
                    ValueSource = r.ValueSource,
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
    #endregion

    #region 录入页选项
    /// <summary>
    /// 录入页运行选项：把后台「系统参数」页维护的开关带给前端（当前只有「尺寸实测值默认填标准值」）。
    /// </summary>
    /// <remarks>
    /// 单独一个端点而不是塞进详情接口：开关是页面级策略，与具体单据无关；
    /// 前端进录入页拉一次即可，开关改了刷新页面生效（参数直查库，不吃实体缓存）。
    /// </remarks>
    /// <returns>录入页选项。</returns>
    [HttpGet("entry-options")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<EntryOptionsDto> GetEntryOptions() => Ok(new EntryOptionsDto
    {
        PrefillMeasureValue = IqcSysParamService.PrefillMeasureValue()
    });
    #endregion

    #region 审核与复检
    /// <summary>
    /// 提交处置/审核结论（FR-06/FR-07，独立审核动作）。
    /// 接收人工最终处置（接收 / 拒收 / 让步接收 + 批准人），落库并锁定检验单。
    /// 反向覆盖（拒收改接收 / 接收改拒收）不被允许，须走复检流程。
    /// </summary>
    /// <param name="id">检验单编号。</param>
    /// <param name="dto">处置请求。</param>
    /// <returns>处置结果；已锁定/不存在/非法结论返回相应状态码。</returns>
    [HttpPost("{id}/disposition")]
    [IqcPermission(IqcPermission.ReviewDisposition)]
    public ActionResult<DispositionResultDto> Review(Int32 id, [FromBody] DispositionReviewDto dto)
        => Map(new DispositionService().Review(id, dto));

    /// <summary>
    /// 生成复检单（FR-03 / §4.3）：为已完成的检验单在同 RC Line 下创建 InspectCount+1 的新单，
    /// 检验项按原单快照复制、逐件网格重置为空，原单永久保留且不被修改。
    /// </summary>
    /// <param name="id">原检验单 Id。</param>
    /// <returns>复检单摘要（新单号、检验次数、指向的原单号）；原单未完成或已作废返回 409。</returns>
    [HttpPost("{id}/recheck")]
    [IqcPermission(IqcPermission.SubmitOrder)]
    public ActionResult<RecheckResultDto> Recheck(Int32 id) => Map(new RecheckService().Recheck(id));
    #endregion

    #region 结果映射
    /// <summary>
    /// 把服务层结果映射成 HTTP 响应：成功 200 + 值，其余按业务状态转 400 / 404 / 409。
    /// </summary>
    /// <typeparam name="T">返回值类型。</typeparam>
    /// <param name="result">服务层结果。</param>
    /// <returns>对应的 MVC 结果。</returns>
    private ActionResult<T> Map<T>(ServiceResult<T> result)
    {
        if (result.IsSuccess) return Ok(result.Value);

        return Failure(result);
    }

    /// <summary>
    /// 把失败的服务层结果映射成带统一错误体的 400 / 404 / 409。
    /// </summary>
    /// <typeparam name="T">返回值类型。</typeparam>
    /// <param name="result">失败结果。</param>
    /// <returns>对应的 MVC 结果。</returns>
    private static ActionResult Failure<T>(ServiceResult<T> result)
    {
        switch (result.Status)
        {
            case ServiceStatus.NotFound:
                return new NotFoundObjectResult(new ApiError { Code = 404, Message = result.Message });
            case ServiceStatus.Conflict:
                return new ConflictObjectResult(new ApiError { Code = 409, Message = result.Message });
            default:
                return new BadRequestObjectResult(new ApiError { Code = 400, Message = result.Message });
        }
    }
    #endregion
}
