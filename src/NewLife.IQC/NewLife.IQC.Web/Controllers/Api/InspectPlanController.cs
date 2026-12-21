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
/// 物料检验方案查询接口（对应 Doc/04 端点 <c>GET /api/inspect-plan</c>）。
/// </summary>
/// <remarks>
/// 返回物料默认“已发布”检验方案的适用项，供前端“检验项动态配置”阶段预载默认勾选项。
/// 方案明细名称优先取检验项目字典（<see cref="InspectItem"/>），缺失则回落到项目编码。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/inspect-plan")]
public class InspectPlanController : ControllerBase
{
    /// <summary>
    /// 获取物料默认检验方案的适用项。
    /// </summary>
    /// <param name="itemCode">料号（物料编码）。</param>
    /// <returns>方案 DTO；无方案返回 404。</returns>
    [HttpGet]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<InspectPlanDto> Get([FromQuery] String itemCode)
    {
        if (String.IsNullOrEmpty(itemCode))
            return BadRequest(new ApiError { Code = 400, Message = "料号(itemCode)不能为空" });

        EffectivePlanSet plans;
        IList<InspectPlanLine> items;
        IList<MissingSpecItem> missing;
        try
        {
            var resolver = new PlanResolveService();
            plans = resolver.FindEffectivePlans(itemCode);
            // 宽松模式（Doc/18 P2）：缺规格测量项跳过并返回清单，不阻塞建单；
            // 质检员在录入页尺寸区就地补录（POST /api/dimension-spec/quick）后即可用。
            missing = new List<MissingSpecItem>();
            items = resolver.FindEffectiveItemsLenient(itemCode, plans, missing);
        }
        catch (IqcBusinessException ex) when (ex.Message.Contains("未配置任何") || ex.Message.Contains("不存在"))
        {
            return NotFound(new ApiError { Code = 404, Message = ex.Message });
        }
        catch (IqcBusinessException ex)
        {
            return BadRequest(new ApiError { Code = 400, Message = ex.Message });
        }

        var plan = plans.Primary;
        var item = ItemMaster.FindByItemCode(itemCode.Trim());

        var dto = new InspectPlanDto
        {
            ItemCode = itemCode,
            PlanCode = plan.PlanCode,
            Version = plan.Version,
            CategoryId = item?.CategoryId ?? 0,
            MissingSpecs = missing.Select(m => new MissingSpecDto
            {
                InspectItemCode = m.InspectItemCode,
                ItemName = m.ItemName,
                Equipment = m.Equipment
            }).ToList(),
            Items = items.Select(i =>
            {
                var dict = InspectItem.FindByInspectItemCode(i.InspectItemCode);
                return new InspectPlanLineDto
                {
                    InspectItemCode = i.InspectItemCode,
                    ItemName = dict?.ItemName ?? i.InspectItemCode,
                    Category = i.Category,
                    Equipment = i.Equipment,
                    StdValue = i.StdValue,
                    UpperLimit = i.UpperLimit,
                    LowerLimit = i.LowerLimit,
                    Unit = i.Unit,
                    DecimalPlaces = i.DecimalPlaces,
                    IncludeUpper = i.IncludeUpper,
                    IncludeLower = i.IncludeLower,
                    Ac = i.Ac,
                    IsKeyItem = i.IsKeyItem,
                    ForbidConcession = i.ForbidConcession,
                    DefaultSampleCount = i.DefaultSampleCount,
                    ReferenceValue = i.ReferenceValue,
                    Basis = i.Basis
                };
            }).ToList()
        };

        return Ok(dto);
    }
}
