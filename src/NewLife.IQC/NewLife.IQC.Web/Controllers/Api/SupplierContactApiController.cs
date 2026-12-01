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
/// 供应商联系人维护接口（FR-00 / B3 配套，Doc/04 §4.9）。
/// </summary>
/// <remarks>
/// <para>
/// 联系人属<b>本地质量数据</b>：主数据同步（API-02）不覆盖它（见 <see cref="MasterDataSyncService"/>），
/// 而报告发送的默认收件人正是本表的主联系人邮箱，因此必须有业务侧的维护入口，
/// 不能只依赖 Cube 后台（检验员/主管没有后台账号）。
/// </para>
/// <para>
/// 约束全部在 <see cref="SupplierContactService"/>：供应商须存在、主联系人须启用且有合法邮箱、
/// 一个供应商最多一个主联系人；首个联系人自动当主联系人，主联系人失效时自动移交。
/// 权限取 <see cref="IqcPermission.ConfigurePlan"/>（与方案、料号绑定同为主数据配置口径）。
/// </para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/supplier-contact")]
public class SupplierContactApiController : ControllerBase
{
    private readonly SupplierContactService _service = new();

    /// <summary>
    /// 取看板：供应商列表（含联系人统计）+ 指定供应商的联系人。
    /// </summary>
    /// <param name="supplierCode">选中的供应商编码；为空则只返回供应商列表。</param>
    /// <param name="keyword">供应商关键字（编码 / 名称，模糊）。</param>
    /// <returns>看板数据。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<SupplierContactBoardDto> Get([FromQuery] String supplierCode, [FromQuery] String keyword)
    {
        var stats = _service.GetStats();

        return Ok(new SupplierContactBoardDto
        {
            ServerTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Suppliers = _service.GetSuppliers(keyword).Select(s =>
            {
                stats.TryGetValue(s.SupplierCode, out var st);
                return new SupplierContactSupplierDto
                {
                    SupplierCode = s.SupplierCode,
                    Name = s.Name,
                    ContactCount = st?.Total ?? 0,
                    EnabledCount = st?.EnabledCount ?? 0,
                    PrimaryName = st?.PrimaryName ?? String.Empty,
                    PrimaryEmail = st?.PrimaryEmail ?? String.Empty,
                    HasUsablePrimary = st?.HasUsablePrimary ?? false
                };
            }).ToList(),
            Contacts = _service.GetContacts(supplierCode).Select(ToDto).ToList()
        });
    }

    /// <summary>
    /// 新增或更新联系人（<c>id=0</c> 新增）。
    /// </summary>
    /// <param name="dto">联系人信息。</param>
    /// <returns>落库结果与说明。</returns>
    [HttpPost]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<SupplierContactSaveResultDto> Save([FromBody] SupplierContactSaveDto dto)
    {
        if (dto == null) return BadRequest(new ApiError { Code = 400, Message = "联系人信息不能为空" });

        var result = _service.Save(new SupplierContactInput
        {
            Id = dto.Id,
            SupplierCode = dto.SupplierCode,
            ContactName = dto.ContactName,
            Email = dto.Email,
            Phone = dto.Phone,
            IsPrimary = dto.IsPrimary,
            Enable = dto.Enable
        });

        return Ok(new SupplierContactSaveResultDto
        {
            Contact = ToDto(result.Contact),
            Message = result.Message
        });
    }

    /// <summary>
    /// 删除联系人；删的是主联系人时自动移交给其它可用联系人。
    /// </summary>
    /// <param name="id">联系人行 Id。</param>
    /// <returns>说明文案。</returns>
    [HttpDelete("{id:int}")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<SupplierContactDeleteResultDto> Delete(Int32 id)
    {
        var message = _service.Delete(id);
        if (message == null) return NotFound(new ApiError { Code = 404, Message = $"联系人 {id} 不存在" });

        return Ok(new SupplierContactDeleteResultDto { Message = message });
    }

    private static SupplierContactItemDto ToDto(SupplierContact e) => e == null ? null : new SupplierContactItemDto
    {
        Id = e.Id,
        SupplierCode = e.SupplierCode,
        ContactName = e.ContactName,
        Email = e.Email,
        Phone = e.Phone,
        IsPrimary = e.IsPrimary,
        Enable = e.Enable,
        CreateUserName = e.CreateUserName,
        CreateTime = e.CreateTime,
        UpdateUserName = e.UpdateUserName,
        UpdateTime = e.UpdateTime
    };
}
