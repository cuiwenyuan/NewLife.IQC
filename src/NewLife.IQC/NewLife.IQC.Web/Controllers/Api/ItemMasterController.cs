using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;

using NewLife.Cube;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 物料主数据查询接口（对应 Doc/04 端点 <c>GET /api/item-masters</c>）。
/// </summary>
/// <remarks>
/// 返回启用中的物料主数据列表，供前端物料下拉选择（替换骨架期 Mock，见 Doc/09 契约调整 P1-1）。
/// 支持按物料编码 / 名称关键字模糊过滤（不区分大小写）；过滤与排序收敛在 <see cref="NewLife.IQC.Entities.ItemMaster.FindAllActiveByKeyword"/>，Controller 保持薄层。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/item-masters")]
public class ItemMasterController : ControllerBase
{
    /// <summary>
    /// 获取启用的物料列表。
    /// </summary>
    /// <param name="keyword">可选关键字，按物料编码或名称模糊匹配。</param>
    /// <returns>物料摘要列表（始终 200，空列表表示无匹配）。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<List<ItemMasterDto>> Get([FromQuery] String keyword)
    {
        var list = ItemMaster.FindAllActiveByKeyword(keyword);

        var dtos = list.Select(m => new ItemMasterDto
        {
            ItemCode = m.ItemCode,
            ItemName = m.ItemName,
            Specification = m.Specification,
            Unit = m.Unit,
            DefaultSupplierCode = m.DefaultSupplierCode,
            DefaultSupplierName = String.IsNullOrEmpty(m.DefaultSupplierCode)
                ? null
                : Supplier.FindBySupplierCode(m.DefaultSupplierCode)?.Name,
            Enable = m.Enable
        }).ToList();

        return Ok(dtos);
    }
}
