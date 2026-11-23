using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 缺陷类型字典查询接口（对应 Doc/04 端点 <c>GET /api/defect-dict</c>）。
/// </summary>
/// <remarks>
/// <para>
/// 录入页「不合格处理」区的缺陷类型下拉取此数据。字典本身在魔方后台维护
/// （<c>Areas/Basics/Controllers/DefectDictController.cs</c>），业务侧只读。
/// </para>
/// <para>
/// 只返回 <c>Enable=true</c> 且未删除的项：停用的类型不该再被选中，但既有的
/// <see cref="DefectRecord.DefectCode"/> 保留原值不动（历史单据的分类不能因字典调整而丢失）。
/// </para>
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/defect-dict")]
public class DefectDictApiController : ControllerBase
{
    /// <summary>
    /// 获取启用的缺陷类型列表（按类别、排序编号排序）。
    /// </summary>
    /// <param name="category">可选：只看某类别（Visual/Dimension/Function/Material）。</param>
    /// <returns>缺陷类型列表；无数据返回空数组（不返回 404，前端下拉为空即可）。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<IList<DefectDictItemDto>> Get([FromQuery] String category)
    {
        var list = DefectDict.FindAll()
            .Where(d => d.Enable && d.Deleted == 0)
            .Where(d => String.IsNullOrEmpty(category) || String.Equals(d.Category, category, StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d.Category)
            .ThenBy(d => d.SortCode)
            .ThenBy(d => d.DefectCode)
            .Select(d => new DefectDictItemDto
            {
                DefectCode = d.DefectCode,
                DefectName = d.DefectName,
                Category = d.Category
            })
            .ToList();

        return Ok(list);
    }
}
