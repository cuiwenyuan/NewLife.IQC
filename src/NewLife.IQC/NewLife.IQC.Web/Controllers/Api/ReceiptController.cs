using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;

using NewLife.Cube;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 收货建单接口（API-00 入口，对应 Doc/04 端点 <c>POST /api/receipt</c>）。
/// </summary>
/// <remarks>
/// 将仓库收货单（Receipt + 收货单行）转换为检验单（InspectionOrder）及逐件录入网格，
/// 委托 <see cref="ReceiptService"/> 完成幂等、方案查找、抽样与跨实体事务编排。
/// 幂等键为 <see cref="ReceiptSubmitDto.ExternalReceiptId"/>，重复推送返回已存在结果。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/receipt")]
public class ReceiptController : ControllerBase
{
    private const Int32 MaxSampleCount = 10;

    /// <summary>
    /// 按 RC 号查询收货单抬头与所有行（录入页「RC 快速带入」入口）。
    /// 每行附带「是否已有检验单」标记，供前端标红禁用，防止重复提交撞唯一索引。
    /// </summary>
    /// <param name="rcNumber">收货单号（必填，支持扫码枪输入）。</param>
    /// <returns>抬头 + 行列表；RC 为空返回 400，查无收货单返回 404。</returns>
    [HttpGet("lookup")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<ReceiptLookupDto> Lookup([FromQuery] String rcNumber)
    {
        if (String.IsNullOrWhiteSpace(rcNumber))
            return BadRequest(new ApiError { Code = 400, Message = "收货单号 RC 不能为空" });

        var rc = rcNumber.Trim();
        var receipt = Receipt.FindByRCNumber(rc);
        if (receipt == null)
            return NotFound(new ApiError { Code = 404, Message = $"未找到收货单 {rc}，请确认 RC 号或先通过 API-00 推送收货单" });

        var lines = ReceiptLine.Finder.FindAllByRCNumber(rc) ?? new List<ReceiptLine>();

        var supplier = String.IsNullOrEmpty(receipt.SupplierCode)
            ? null : Supplier.FindBySupplierCode(receipt.SupplierCode);

        var dto = new ReceiptLookupDto
        {
            RCNumber = receipt.RCNumber,
            PONumber = receipt.PONumber,
            SupplierCode = receipt.SupplierCode,
            SupplierName = supplier?.Name,
            ReceivedQty = receipt.ReceivedQty,
            ReceiptDate = receipt.ReceiptDate,
            Status = receipt.Status,
            Lines = lines.OrderBy(l => l.RCLineNo).Select(l =>
            {
                var itemMaster = String.IsNullOrEmpty(l.ItemCode) ? null : ItemMaster.FindByItemCode(l.ItemCode);
                // 查重口径与提交端点一致：同 RC 行 + 当前检验次序（首检 0）
                var existing = InspectionOrder.FindByRCAndLine(l.RCNumber, l.RCLineNo, l.InspectCount);
                return new ReceiptLookupLineDto
                {
                    RCLineNo = l.RCLineNo,
                    PONumber = l.PONumber,
                    POLineNo = l.POLineNo,
                    SequenceNo = l.SequenceNo,
                    ItemCode = l.ItemCode,
                    ItemName = itemMaster?.ItemName,
                    ProductionBatchNo = l.ProductionBatchNo,
                    OrderQty = l.OrderQty,
                    ReceivedQty = l.ReceivedQty,
                    InspectCount = l.InspectCount,
                    HasInspectionOrder = existing != null,
                    ExistingOrderNo = existing?.OrderNo,
                    HasFrozenPlan = l.PlanId > 0
                };
            }).ToList()
        };

        return Ok(dto);
    }

    /// <summary>
    /// 收货单查询（内部角色只读）：收货单号/供应商编码/料号（经收货单行）三条件模糊过滤 + 分页。
    /// </summary>
    /// <remarks>
    /// 权限刻意只挂类级 <c>[EntityAuthorize]</c>（登录即可），不加 <c>IqcPermission</c>——
    /// 内部角色都能只读查询收货进度。<b>供应商账号不在此列</b>：本接口返回全量收货单 + 关联检验单，
    /// 超出 Doc/02「供应商仅可见自家 PO Line 报告」的口径；前端路由守卫把供应商挡在供应商检验报告页。
    /// 每行附带其全部关联检验单（首检 + 历次复检），前端按状态与权限决定链接目标。
    /// </remarks>
    /// <param name="rcNumber">收货单号（模糊，可空）。</param>
    /// <param name="supplierCode">供应商编码（模糊，可空）。</param>
    /// <param name="itemCode">料号（模糊，可空；经收货单行过滤）。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">页大小（默认 20，上限 50）。</param>
    /// <returns>分页的收货单（含行与关联检验单）；三个条件全空时返回最近收货单。</returns>
    [HttpGet("query")]
    public ActionResult<PagedResult<ReceiptQueryDto>> Query(
        [FromQuery] String rcNumber, [FromQuery] String supplierCode, [FromQuery] String itemCode,
        [FromQuery] Int32 pageIndex = 1, [FromQuery] Int32 pageSize = 20)
    {
        pageIndex = pageIndex < 1 ? 1 : pageIndex;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 50);

        var paged = Receipt.Finder.SearchForQuery(rcNumber, supplierCode, itemCode, pageIndex, pageSize, out var total);

        // 一页内的批量取数：行按 ReceiptId 批查、检验单按 RCNumber 批查、名称按主数据逐个（有缓存）。
        var receiptIds = paged.Select(r => r.Id).ToList();
        var rcNumbers = paged.Select(r => r.RCNumber).Where(n => !n.IsNullOrEmpty()).Distinct().ToList();

        var linesByReceipt = ReceiptLine.Finder.FindAllByReceiptIds(receiptIds)
            .GroupBy(l => l.ReceiptId)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.RCLineNo).ToList());

        var ordersByLine = InspectionOrder.Finder.FindAllByRCNumbers(rcNumbers)
            .GroupBy(o => $"{o.RCNumber}|{o.RCLineNo}")
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(o => o.CreateTime).ThenBy(o => o.Id).ToList());

        var supplierNames = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        var itemNames = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);

        var items = paged.Select(r =>
        {
            linesByReceipt.TryGetValue(r.Id, out var lines);
            lines ??= new List<ReceiptLine>();

            var supplierName = ResolveName(supplierNames, r.SupplierCode,
                c => Supplier.Finder.FindByCode(c)?.Name);
            var dto = new ReceiptQueryDto
            {
                RCNumber = r.RCNumber,
                PONumber = r.PONumber,
                SupplierCode = r.SupplierCode,
                SupplierName = supplierName,
                ReceivedQty = r.ReceivedQty,
                ReceiptDate = r.ReceiptDate,
                Status = r.Status,
                Source = r.Source,
                Lines = lines.Select(l =>
                {
                    var itemName = ResolveName(itemNames, l.ItemCode,
                        c => ItemMaster.FindByItemCode(c)?.ItemName);
                    ordersByLine.TryGetValue($"{r.RCNumber}|{l.RCLineNo}", out var orders);
                    orders ??= new List<InspectionOrder>();
                    return new ReceiptQueryLineDto
                    {
                        RCLineNo = l.RCLineNo,
                        PONumber = l.PONumber,
                        POLineNo = l.POLineNo,
                        SequenceNo = l.SequenceNo,
                        ItemCode = l.ItemCode,
                        ItemName = itemName,
                        ProductionBatchNo = l.ProductionBatchNo,
                        OrderQty = l.OrderQty,
                        ReceivedQty = l.ReceivedQty,
                        InspectionOrders = orders.Select(o => new ReceiptQueryOrderDto
                        {
                            Id = o.Id,
                            OrderNo = o.OrderNo,
                            Status = o.Status,
                            Disposition = o.Disposition,
                            InspectCount = o.InspectCount,
                            IsLocked = o.IsLocked
                        }).ToList()
                    };
                }).ToList()
            };
            return dto;
        }).ToList();

        return Ok(new PagedResult<ReceiptQueryDto>
        {
            Total = total,
            PageIndex = pageIndex,
            PageSize = pageSize,
            TotalPages = (Int32)Math.Ceiling((Double)total / pageSize),
            Items = items
        });
    }

    /// <summary>带缓存的主数据名称解析：一页内同编码只查一次。</summary>
    [NonAction]
    private static String ResolveName(Dictionary<String, String> cache, String code, Func<String, String> loader)
    {
        if (String.IsNullOrEmpty(code)) return null;
        if (cache.TryGetValue(code, out var value)) return value;
        value = loader(code);
        cache[code] = value;
        return value;
    }

    /// <summary>
    /// 推送收货单生成检验单。
    /// </summary>
    /// <param name="dto">收货单提交内容。</param>
    /// <returns>建单结果（是否重复 + 检验单号集合）；入参缺失返回 400。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.CreateOrder)]
    public ActionResult<ReceiptGenResult> Post([FromBody] ReceiptSubmitDto dto)
    {
        if (dto == null || String.IsNullOrEmpty(dto.RCNumber))
            return BadRequest(new ApiError { Code = 400, Message = "收货单号(RCNumber)不能为空" });
        if (dto.Lines == null || dto.Lines.Count == 0)
            return BadRequest(new ApiError { Code = 400, Message = "收货单行不能为空" });

        // 映射与建单都下沉到服务层：API-07（本系统拉取）走同一个 Import，避免两条链路两套口径。
        var result = new ReceiptService(MaxSampleCount).Import(dto.ToSyncItem());

        return Ok(new ReceiptGenResult
        {
            IsDuplicate = result.IsDuplicate,
            OrderNos = result.Orders.Select(o => o.OrderNo).ToList(),
            NoPlanWarnings = result.NoPlanWarnings
        });
    }
}
