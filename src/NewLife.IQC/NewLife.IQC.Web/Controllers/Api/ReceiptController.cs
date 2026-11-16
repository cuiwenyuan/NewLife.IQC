using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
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
    /// 推送收货单生成检验单。
    /// </summary>
    /// <param name="dto">收货单提交内容。</param>
    /// <returns>建单结果（是否重复 + 检验单号集合）；入参缺失返回 400。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.CreateOrder)]
    public ActionResult<ReceiptGenResultDto> Post([FromBody] ReceiptSubmitDto dto)
    {
        if (dto == null || String.IsNullOrEmpty(dto.RCNumber))
            return BadRequest(new ApiError { Code = 400, Message = "收货单号(RCNumber)不能为空" });
        if (dto.Lines == null || dto.Lines.Count == 0)
            return BadRequest(new ApiError { Code = 400, Message = "收货单行不能为空" });

        var receipt = new Receipt
        {
            RCNumber = dto.RCNumber,
            PONumber = dto.PONumber,
            SupplierCode = dto.SupplierCode,
            ReceivedQty = dto.ReceivedQty,
            ReceiptDate = dto.ReceiptDate,
            ExternalReceiptId = dto.ExternalReceiptId,
            Source = String.IsNullOrEmpty(dto.Source) ? "Api" : dto.Source,
            Creator = dto.Creator
        };

        var lines = dto.Lines.Select(l => new ReceiptLine
        {
            RCNumber = dto.RCNumber,
            RCLineNo = l.RCLineNo,
            PONumber = l.PONumber,
            POLineNo = l.POLineNo,
            SequenceNo = l.SequenceNo,
            MaterialCode = l.MaterialCode,
            OrderQty = l.OrderQty,
            ReceivedQty = l.ReceivedQty,
            InspectCount = 0
        }).ToList();

        var result = new ReceiptService(MaxSampleCount).GenerateFromReceipt(receipt, lines, dto.Creator);

        return Ok(new ReceiptGenResultDto
        {
            IsDuplicate = result.IsDuplicate,
            OrderNos = result.Orders.Select(o => o.OrderNo).ToList()
        });
    }
}
