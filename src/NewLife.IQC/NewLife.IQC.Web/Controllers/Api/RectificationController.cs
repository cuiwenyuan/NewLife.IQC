using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 整改记录接口（对应 Doc/12 C-10）：不合格单上的「原因 → 临时措施 → 长期措施 → 下批验证」闭环。
/// </summary>
/// <remarks>
/// <para>业务规则全部在 <see cref="RectificationService"/>（只能挂不合格单、快照服务端填、闭环不可改、验证必须给批号），
/// 本控制器只做参数搬运与映射，避免换个入口就把规则绕过去。</para>
/// <para>权限：读用 <see cref="IqcPermission.EnterResult"/>（复检时检验员要看到上批整改要求），
/// 写用 <see cref="IqcPermission.ReviewDisposition"/>（登记与验证据闭环属主管动作）。</para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/rectification")]
public class RectificationController : ControllerBase
{
    private readonly RectificationService _service = new();

    /// <summary>
    /// 取某张检验单的整改记录。
    /// </summary>
    /// <param name="orderId">检验单 Id（必填）。</param>
    /// <returns>检验单摘要 + 整改列表；单据不存在返回 404。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<RectificationListDto> Get([FromQuery] Int32 orderId)
    {
        if (orderId <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "orderId 不能为空" });

        var order = InspectionOrder.FindById(orderId);
        if (order == null)
            return NotFound(new ApiError { Code = 404, Message = $"检验单 {orderId} 不存在" });

        return Ok(new RectificationListDto
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            Disposition = order.Disposition,
            IsLocked = order.IsLocked,
            Items = _service.ListByOrder(order.Id).Select(ToDto).ToList()
        });
    }

    /// <summary>
    /// 取某 RC 行下未闭环的整改（复检 / 继续检验时带出提示）。
    /// </summary>
    /// <param name="rcNumber">收货单号（必填）。</param>
    /// <param name="rcLineNo">收货单行号（必填）。</param>
    /// <returns>未闭环整改列表（可能为空）。</returns>
    [HttpGet("pending")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<RectificationListDto> Pending([FromQuery] String rcNumber, [FromQuery] Int32 rcLineNo)
    {
        if (rcNumber.IsNullOrWhiteSpace() || rcLineNo <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "请提供 rcNumber 与 rcLineNo" });

        return Ok(new RectificationListDto
        {
            RCNumber = rcNumber.Trim(),
            RCLineNo = rcLineNo,
            Items = _service.ListPendingByRCLine(rcNumber, rcLineNo).Select(ToDto).ToList()
        });
    }

    /// <summary>
    /// 登记 / 修改整改记录。
    /// </summary>
    /// <param name="dto">整改内容；<c>Id</c> 为 0 表示新增。</param>
    /// <returns>落库后的整改记录；业务校验不通过由异常过滤器转 400。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.ManageRectification)]
    public ActionResult<RectificationDto> Post([FromBody] RectificationSaveDto dto)
    {
        if (dto == null)
            return BadRequest(new ApiError { Code = 400, Message = "整改内容不能为空" });

        var entity = _service.Save(new RectificationService.RectificationInput
        {
            Id = dto.Id,
            OrderId = dto.OrderId,
            Cause = dto.Cause,
            InterimAction = dto.InterimAction,
            LongTermAction = dto.LongTermAction,
            Owner = dto.Owner,
            DueDate = dto.DueDate
        });

        return Ok(ToDto(entity));
    }

    /// <summary>
    /// 登记下批验证结论：Pass 闭环，Fail 继续跟踪。
    /// </summary>
    /// <param name="id">整改记录 Id。</param>
    /// <param name="dto">验证批号 + 结论 + 说明。</param>
    /// <returns>更新后的整改记录。</returns>
    [HttpPost("{id:int}/verify")]
    [IqcPermission(IqcPermission.ManageRectification)]
    public ActionResult<RectificationDto> Verify(Int32 id, [FromBody] RectificationVerifyDto dto)
    {
        if (dto == null)
            return BadRequest(new ApiError { Code = 400, Message = "验证内容不能为空" });

        var entity = _service.Verify(id, dto.VerifyBatchNo, dto.Result, dto.Remark);

        return Ok(ToDto(entity));
    }

    /// <summary>实体 → 出参（日期 default 转 null，前端好判空）。</summary>
    private static RectificationDto ToDto(Rectification e) => new()
    {
        Id = e.Id,
        OrderId = e.OrderId,
        OrderNo = e.OrderNo,
        RCNumber = e.RCNumber,
        RCLineNo = e.RCLineNo,
        SupplierCode = e.SupplierCode,
        ItemCode = e.ItemCode,
        Cause = e.Cause,
        InterimAction = e.InterimAction,
        LongTermAction = e.LongTermAction,
        Owner = e.Owner,
        DueDate = e.DueDate == default ? null : e.DueDate,
        Status = e.Status,
        VerifyBatchNo = e.VerifyBatchNo,
        VerifyResult = e.VerifyResult,
        VerifyDate = e.VerifyDate == default ? null : e.VerifyDate,
        VerifyRemark = e.VerifyRemark,
        CreateUserName = e.CreateUserName,
        CreateTime = e.CreateTime,
        UpdateUserName = e.UpdateUserName,
        UpdateTime = e.UpdateTime
    };
}
