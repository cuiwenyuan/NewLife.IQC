using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Contracts;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Integration;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 外部系统对接接口（FR-09 API-02 / API-03 / API-04 / API-05）。使用 appId + Token + IP 白名单认证，不走 Cube 会话。
/// </summary>
/// <remarks>
/// 路由前缀 <c>api/integrations</c> 与内部业务 API 隔离；所有端点挂 <see cref="ExternalApiAuthAttribute"/>，
/// 不挂 EntityAuthorize / IqcPermission，避免被 Cube 登录态拦截。
/// 每次调用由 <see cref="ApiLogAttribute"/> 写入接口日志，供追溯与重放（FR-09-02）。
/// </remarks>
[ApiController]
[ExternalApiAuth]
[ApiLog]
[Menu(0, false)]
[Route("api/integrations")]
public class IntegrationController : ControllerBase
{
    private readonly MasterDataSyncService _service;
    private readonly ReceiptSyncService _receiptSync;
    private readonly MasterDataPullService _masterPull;

    /// <summary>实例化外部集成控制器。</summary>
    /// <param name="receiptSync">收货单拉取服务（API-07）。</param>
    /// <param name="masterPull">主数据拉取服务（API-08 / API-09）。</param>
    public IntegrationController(ReceiptSyncService receiptSync, MasterDataPullService masterPull)
    {
        _service = new MasterDataSyncService();
        _receiptSync = receiptSync;
        _masterPull = masterPull;
    }

    /// <summary>批量同步供应商主数据（API-02）。</summary>
    /// <param name="items">供应商同步行集合。</param>
    /// <returns>同步统计（新增/更新/跳过）与逐条明细。</returns>
    [HttpPost("suppliers")]
    public ActionResult<MasterDataSyncResult> Suppliers([FromBody] List<SupplierSyncItem> items)
    {
        if (items == null || items.Count == 0)
            return BadRequest(new { code = 400, message = "同步数据不能为空" });

        return Ok(_service.SyncSuppliers(items));
    }

    /// <summary>批量同步物料主数据（API-03）。仅同步 ERP 字段，不覆盖本地质量字段。</summary>
    /// <param name="items">物料同步行集合。</param>
    /// <returns>同步统计（新增/更新/跳过）与逐条明细。</returns>
    [HttpPost("item-masters")]
    public ActionResult<MasterDataSyncResult> ItemMasters([FromBody] List<ItemMasterSyncItem> items)
    {
        if (items == null || items.Count == 0)
            return BadRequest(new { code = 400, message = "同步数据不能为空" });

        return Ok(_service.SyncItemMasters(items));
    }

    /// <summary>推送收货单并生成检验单（API-00 的外部凭证版本）。</summary>
    /// <param name="item">收货单同步行（含抬头与行）。</param>
    /// <returns>建单结果（是否重复 + 检验单号集合）；RC 或行缺失返回 400。</returns>
    /// <remarks>
    /// 与内部 <c>POST /api/receipt</c> 的差别只有认证方式：本端点走 <see cref="ExternalApiAuthAttribute"/>（appId + Token + IP 白名单），
    /// 供 ERP/OA 无人值守调用；内部端点继续用 Cube 会话 + <c>IqcPermission</c>，供 SPA 与人工补录。
    /// 建单逻辑完全一致——都走 <see cref="ReceiptService.Import"/>，幂等键、方案冻结、抽样、事务不分叉。
    /// </remarks>
    [HttpPost("receipts")]
    public ActionResult<ReceiptGenResult> Receipts([FromBody] ReceiptSyncItem item)
    {
        if (item == null || String.IsNullOrWhiteSpace(item.RCNumber))
            return BadRequest(new { code = 400, message = "收货单号(RCNumber)不能为空" });
        if (item.Lines == null || item.Lines.Count == 0)
            return BadRequest(new { code = 400, message = "收货单行不能为空" });

        // 推来的单标记为 Api（拉取侧默认 Sync），便于事后区分数据来源
        if (String.IsNullOrEmpty(item.Source)) item.Source = "Api";

        var result = new ReceiptService().Import(item);
        return Ok(new ReceiptGenResult
        {
            IsDuplicate = result.IsDuplicate,
            OrderNos = result.Orders.Select(o => o.OrderNo).ToList(),
            NoPlanWarnings = result.NoPlanWarnings
        });
    }

    /// <summary>查询检验结果（API-04，只读）。按 PO 行 / 检验单号 / 收货单号精确过滤。</summary>
    /// <param name="q">查询条件（含分页）。</param>
    /// <returns>整批结论层级的检验结果分页列表；无匹配返回空列表。</returns>
    [HttpGet("results")]
    public ActionResult<PagedResult<ExternalInspectionResultDto>> Results([FromQuery] ExternalResultQueryDto q)
    {
        q ??= new ExternalResultQueryDto();

        var pageIndex = q.PageIndex < 1 ? 1 : q.PageIndex;
        var pageSize = q.PageSize < 1 ? 20 : (q.PageSize > 200 ? 200 : q.PageSize);

        // 全部条件为空等于全表扫描，外部接口不应允许，要求至少一个过滤条件。
        if (String.IsNullOrWhiteSpace(q.OrderNo) && String.IsNullOrWhiteSpace(q.RCNumber) &&
            String.IsNullOrWhiteSpace(q.PONumber) && String.IsNullOrWhiteSpace(q.POLineNo) &&
            String.IsNullOrWhiteSpace(q.SupplierCode) && !q.DateFrom.HasValue && !q.DateTo.HasValue)
            return BadRequest(new { code = 400, message = "请至少提供一个查询条件（orderNo / rcNumber / poNumber / poLineNo / supplierCode / dateFrom / dateTo）" });

        var list = InspectionOrder.SearchForIntegration(q.OrderNo, q.RCNumber, q.PONumber, q.POLineNo,
            q.SupplierCode, q.DateFrom, q.DateTo, pageIndex, pageSize, out var total);

        return Ok(new PagedResult<ExternalInspectionResultDto>
        {
            Total = total,
            PageIndex = pageIndex,
            PageSize = pageSize,
            TotalPages = (Int32)Math.Ceiling((Double)total / pageSize),
            Items = list.Select(ToExternalDto).ToList()
        });
    }

    /// <summary>主动拉取收货单（API-07，拉取模式）：本系统按水位向 ERP/OA 取收货单并生成检验单。</summary>
    /// <param name="since">可选：显式起点（补拉历史/排障用）；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>同步统计（拉取/新建/跳过/失败 + 失败明细）。</returns>
    /// <remarks>
    /// 与 API-00（<c>POST /api/receipt</c> 推送建单）互补：
    /// ERP 无法主动调用本系统时，改由本系统去拉。两条链路共用 <see cref="ReceiptService.Import"/>，口径一致。
    /// </remarks>
    [HttpPost("receipts/pull")]
    public async Task<ActionResult<ReceiptSyncService.SyncResult>> PullReceipts([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _receiptSync.SyncAsync(since, cancellationToken);
        return Ok(result);
    }

    /// <summary>主动拉取供应商主数据（API-08，拉取模式）：本系统按水位向 ERP/OA 取供应商后 Upsert。</summary>
    /// <param name="since">可选：显式起点（补拉历史/排障用）；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>拉取统计（新增/更新/跳过）。</returns>
    /// <remarks>
    /// 与 API-02（<c>POST /api/integrations/suppliers</c> 推送）互补，落库同为 <see cref="MasterDataSyncService.SyncSuppliers"/>：
    /// 自然键幂等，供应商联系人（<c>SupplierContact</c>）不被覆盖。
    /// </remarks>
    [HttpPost("suppliers/pull")]
    public async Task<ActionResult<MasterDataPullService.PullResult>> PullSuppliers([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _masterPull.PullSuppliersAsync(since, cancellationToken);
        return Ok(result);
    }

    /// <summary>主动拉取物料主数据（API-09，拉取模式）：本系统按水位向 ERP/OA 取物料后 Upsert。</summary>
    /// <param name="since">可选：显式起点（补拉历史/排障用）；为空按水位增量。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>拉取统计（新增/更新/跳过）。</returns>
    /// <remarks>
    /// 与 API-03（<c>POST /api/integrations/item-masters</c> 推送）互补；本地质量字段（默认供应商等）不被覆盖。
    /// </remarks>
    [HttpPost("item-masters/pull")]
    public async Task<ActionResult<MasterDataPullService.PullResult>> PullItemMasters([FromQuery] DateTime? since, CancellationToken cancellationToken)
    {
        var result = await _masterPull.PullItemMastersAsync(since, cancellationToken);
        return Ok(result);
    }

    /// <summary>取消收货单（API-05）：关联检验单批量置为已作废。</summary>    /// <param name="req">取消请求，含收货单号。</param>
    /// <returns>受影响检验单数量；收货单号为空返回 400，收货单不存在返回 404。</returns>
    [HttpPost("receipts/cancel")]
    public ActionResult<ReceiptCancelResult> CancelReceipt([FromBody] ReceiptCancelRequest req)
    {
        if (req == null || String.IsNullOrWhiteSpace(req.RCNumber))
            return BadRequest(new { code = 400, message = "收货单号(RCNumber)不能为空" });

        // 取消逻辑下沉到 ReceiptService，接口重放复用同一实现（避免两套语义）。
        var result = new ReceiptService().CancelByRCNumber(req.RCNumber.Trim());
        if (result == null)
            return NotFound(new { code = 404, message = $"收货单 {req.RCNumber} 不存在" });

        return Ok(new ReceiptCancelResult
        {
            RCNumber = result.Receipt.RCNumber,
            AffectedOrders = result.AffectedOrders,
            Message = $"收货单 {result.Receipt.RCNumber} 已取消，{result.AffectedOrders} 张检验单置为已作废"
        });
    }

    private static ExternalInspectionResultDto ToExternalDto(InspectionOrder o) => new()
    {
        OrderNo = o.OrderNo,
        RCNumber = o.RCNumber,
        RCLineNo = o.RCLineNo,
        PONumber = o.PONumber,
        POLineNo = o.POLineNo,
        SequenceNo = o.SequenceNo,
        InspectCount = o.InspectCount,
        ItemCode = o.ItemCode,
        SupplierCode = o.SupplierCode,
        Status = o.Status,
        Disposition = o.Disposition,
        DispositionApprover = o.DispositionApprover,
        DispositionDate = o.DispositionDate,
        SubmitTime = o.SubmitTime,
        CreateTime = o.CreateTime
    };
}

/// <summary>收货单取消结果。</summary>
public class ReceiptCancelResult
{
    /// <summary>收货单号。</summary>
    public String RCNumber { get; set; }

    /// <summary>受影响的检验单数量。</summary>
    public Int32 AffectedOrders { get; set; }

    /// <summary>结果说明。</summary>
    public String Message { get; set; }
}