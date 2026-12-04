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

        var lines = ReceiptLine.FindAllByRCNumber(rc) ?? new List<ReceiptLine>();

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
