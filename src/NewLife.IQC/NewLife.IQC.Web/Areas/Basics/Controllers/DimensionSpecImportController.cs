using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NewLife.Cube;
using NewLife.IQC.Contracts;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Reporting;
using NewLife.IQC.Web.Security;
using XCode.Membership;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>料号尺寸规格维护页（Doc/14）：模板下载、复制、Excel 导入与就地补录。</summary>
/// <remarks>
/// <para>页面由 IQC 自建皮肤承载（Doc/21）；本控制器只做文件与结果形态转换，业务校验在 Services。</para>
/// <para>权限分两档，与迁移前 <c>/api/dimension-spec/*</c> 一致：后台维护动作（模板/查询/导出/复制/导入/统计）
/// 要 <see cref="IqcPermission.ConfigurePlan"/>；检验现场动作（就地补录/规格族/同族参考）要
/// <see cref="IqcPermission.EnterResult"/>，质检员没有后台配置权限也应能补录。</para>
/// </remarks>
[BasicsArea]
[Menu(69, true, Icon = "fa-table")]
[DisplayName("尺寸规格导入")]
public class DimensionSpecImportController : IqcOpsController
{
    private const Int64 MaxFileBytes = 10 * 1024 * 1024;
    private readonly DimensionSpecImportService _importer = new();
    private readonly DimensionSpecCopyService _copier = new();
    private readonly DimensionSpecQuickService _quick = new();
    private readonly ILogger<DimensionSpecImportController> _logger;

    /// <summary>本页写操作涉及的业务权限点：导入/复制属后台配置动作。</summary>
    protected override IqcPermission[] WritePermissions => [IqcPermission.ConfigurePlan];

    /// <summary>构造控制器。</summary>
    /// <param name="logger">日志器，可由 DI 注入。</param>
    public DimensionSpecImportController(ILogger<DimensionSpecImportController> logger = null) => _logger = logger;

    /// <summary>菜单入口：跳到皮肤 SPA 同名路由。</summary>
    /// <returns>重定向到 /Basics/DimensionSpecImport。</returns>
    [HttpGet]
    [EntityAuthorize]
    public ActionResult Index() => Redirect("/Basics/DimensionSpecImport");

    /// <summary>下载长表 Excel 模板。</summary>
    /// <returns>xlsx 文件。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public IActionResult Template()
    {
        var bytes = DimensionSpecExcel.BuildTemplate();
        var name = $"IQC-尺寸规格导入模板-{DateTime.Now:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }

    /// <summary>列出可作为复制源的料号。</summary>
    /// <returns>按料号排序的源料号摘要。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Sources()
    {
        var items = ItemMaster.FindAll().ToDictionary(e => e.ItemCode, StringComparer.OrdinalIgnoreCase);
        var groups = ItemDimensionSpec.FindAll().Where(e => e.Enable != false)
            .GroupBy(e => e.ItemCode, StringComparer.OrdinalIgnoreCase);

        IList<DimensionSpecSourceDto> list = new List<DimensionSpecSourceDto>();
        foreach (var g in groups)
        {
            items.TryGetValue(g.Key, out var item);
            var planId = InspectPlan.ResolvePlanId(item, InspectPlan.CategoryDimension);
            var plan = planId > 0 ? InspectPlan.FindById(planId) : null;
            list.Add(new DimensionSpecSourceDto
            {
                ItemCode = g.Key,
                ItemName = item?.ItemName,
                SpecCount = g.Count(),
                DimensionPlanTitle = plan == null ? null : $"{plan.PlanCode} v{plan.Version}"
            });
        }
        return Json(0, null, list.OrderBy(e => e.ItemCode).ToList());
    }

    /// <summary>取指定料号的规格行，供勾选复制项目。</summary>
    /// <param name="itemCode">源料号。</param>
    /// <returns>规格行列表。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Rows([FromQuery] String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode)) return Json(400, "itemCode 不能为空");

        var dict = InspectItem.FindAll().ToDictionary(e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);
        var list = ItemDimensionSpec.FindAllByItemCode(itemCode.Trim()).Select(s =>
        {
            dict.TryGetValue(s.InspectItemCode, out var d);
            return new DimensionSpecSourceRowDto
            {
                InspectItemCode = s.InspectItemCode,
                ItemName = d?.ItemName,
                StdValue = s.StdValue,
                UpperLimit = s.UpperLimit,
                LowerLimit = s.LowerLimit,
                Unit = s.Unit,
                Enable = s.Enable
            };
        }).OrderBy(e => e.InspectItemCode).ToList();

        return Json(0, null, list);
    }

    /// <summary>导出指定料号的现有规格为长表 xlsx。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>xlsx 文件。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public IActionResult Export([FromQuery] String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode)) return Json(400, "itemCode 不能为空");

        var specs = ItemDimensionSpec.FindAllByItemCode(itemCode.Trim());
        if (specs.Count == 0) return Json(404, $"料号 {itemCode} 没有可导出的规格");

        var bytes = DimensionSpecExcel.BuildForItem(itemCode.Trim(), specs);
        var name = $"IQC-尺寸规格-{itemCode.Trim()}-{DateTime.Now:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }

    /// <summary>从源料号复制规格到多个目标料号。</summary>
    /// <param name="dto">复制请求。</param>
    /// <returns>复制结果。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Copy([FromBody] DimensionSpecCopyDto dto)
    {
        if (dto == null || String.IsNullOrWhiteSpace(dto.SourceItemCode) || String.IsNullOrWhiteSpace(dto.TargetItemCodes))
            return Json(400, "源料号与目标料号都不能为空");

        if (!Enum.TryParse<DimensionSpecConflictStrategy>(dto.Strategy, true, out var strategy))
            return Json(400, $"冲突策略 {dto.Strategy} 非法（Overwrite / Skip / Error）");

        var result = _copier.Copy(dto.SourceItemCode, dto.TargetItemCodes,
            dto.InspectItemCodes, strategy, dto.CopyDimensionPlan);

        DimensionSpecCopyResultDto response = new()
        {
            Success = result.Success,
            Message = result.Message,
            Inserted = result.Inserted,
            Updated = result.Updated,
            Skipped = result.Skipped,
            PlanBound = result.PlanBound,
            Errors = result.Errors.ToList()
        };
        return Json(result.Success ? 0 : 400, result.Message, response);
    }

    /// <summary>上传长表 Excel 并导入。</summary>
    /// <param name="file">xlsx 文件（表单字段名 file）。</param>
    /// <returns>导入结果。</returns>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Import(IFormFile file)
    {
        if (file == null || file.Length == 0) return Json(400, "请选择要导入的 Excel 文件");
        if (file.Length > MaxFileBytes) return Json(400, "Excel 文件不能超过 10MB");

        var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
        if (ext != ".xlsx") return Json(400, "仅支持 .xlsx 格式（模板即为 .xlsx）");

        IList<DimensionSpecRow> rows;
        try
        {
            using MemoryStream ms = new();
            file.CopyTo(ms);
            ms.Position = 0;
            rows = DimensionSpecExcel.Parse(ms);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "尺寸规格 Excel 解析失败");
            return Json(400, $"Excel 读取失败：{ex.Message}");
        }

        try
        {
            var result = _importer.Import(rows, OperatorName);
            DimensionSpecImportResultDto dto = new()
            {
                Success = result.Success,
                TotalRows = result.TotalRows,
                Inserted = result.Inserted,
                Updated = result.Updated,
                Message = result.Success
                    ? $"导入成功：新建 {result.Inserted} 行，更新 {result.Updated} 行"
                    : $"导入失败：{result.Errors.Count} 行有误，整批未落库",
                Errors = result.Errors.Select(e => new DimensionSpecImportErrorDto
                {
                    RowNo = e.RowNo, ItemCode = e.ItemCode, InspectItemCode = e.InspectItemCode, Message = e.Message
                }).ToList()
            };
            return Json(result.Success ? 0 : 400, dto.Message, dto);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "尺寸规格导入落库失败");
            return Json(400, $"导入失败：{ex.Message}");
        }
    }

    /// <summary>就地补录（Doc/18 P2）：检验员录入时查图纸补标准值。</summary>
    /// <param name="dto">补录请求。</param>
    /// <returns>补录结果。</returns>
    /// <remarks>权限用 EnterResult 而非后台配置位：补录属于检验动作的一部分。</remarks>
    [HttpPost]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult Quick([FromBody] DimensionSpecQuickDto dto)
    {
        if (dto == null) return Json(400, "请求体不能为空");

        var result = _quick.QuickAdd(new DimensionSpecQuickRequest
        {
            ItemCode = dto.ItemCode,
            SpecFamilyId = dto.SpecFamilyId,
            Rows = dto.Rows.Select(r => new DimensionSpecQuickRow
            {
                InspectItemCode = r.InspectItemCode,
                StdValue = r.StdValue,
                UpperDeviation = r.UpperDeviation,
                LowerDeviation = r.LowerDeviation,
                UpperLimit = r.UpperLimit,
                LowerLimit = r.LowerLimit,
                Unit = r.Unit,
                DecimalPlaces = r.DecimalPlaces,
                Equipment = r.Equipment,
                ReferenceValue = r.ReferenceValue
            }).ToList()
        });

        var response = new DimensionSpecQuickResultDto
        {
            Success = result.Success,
            Message = result.Message,
            Inserted = result.Inserted,
            Updated = result.Updated,
            SpecFamilyBound = result.SpecFamilyBound,
            Errors = result.Errors
        };
        return Json(result.Success ? 0 : 400, result.Message, response);
    }

    /// <summary>启用中的规格族清单（补录面板下拉数据源）。</summary>
    /// <returns>规格族选项。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult SpecFamilies()
    {
        var dict = InspectPlan.FindAll().ToDictionary(p => p.Id, p => $"{p.PlanCode} v{p.Version}");
        var list = SpecFamily.FindAll().Where(f => f.Enable && f.Deleted == 0)
            .Select(f => new SpecFamilyOptionDto
            {
                Id = f.Id,
                FamilyCode = f.FamilyCode,
                FamilyName = f.FamilyName,
                DimensionPlanTitle = f.DefaultDimensionPlanId > 0 && dict.TryGetValue(f.DefaultDimensionPlanId, out var t) ? t : null
            }).OrderBy(f => f.FamilyCode).ToList();
        return Json(0, null, list);
    }

    /// <summary>同规格族其他料号的已录规格（Doc/18 P3 参考）。</summary>
    /// <param name="specFamilyId">规格族 Id。</param>
    /// <param name="excludeItemCode">排除的料号。</param>
    /// <returns>按料号分组的规格行。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult FamilyReference([FromQuery] Int32 specFamilyId, [FromQuery] String excludeItemCode)
    {
        if (specFamilyId <= 0) return Json(400, "specFamilyId 不能为空");

        var items = ItemMaster.FindAllBySpecFamilyId(specFamilyId)
            .Where(m => m.Enable && (String.IsNullOrEmpty(excludeItemCode) || !m.ItemCode.EqualIgnoreCase(excludeItemCode)))
            .ToDictionary(m => m.ItemCode, m => m.ItemName, StringComparer.OrdinalIgnoreCase);
        var dict = InspectItem.FindAll().ToDictionary(e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);

        var rows = new List<DimensionSpecFamilyRowDto>();
        foreach (var code in items.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var s in ItemDimensionSpec.FindAllByItemCode(code).Where(s => s.Enable != false))
            {
                dict.TryGetValue(s.InspectItemCode, out var d);
                rows.Add(new DimensionSpecFamilyRowDto
                {
                    ItemCode = code,
                    ItemName = items[code],
                    InspectItemCode = s.InspectItemCode,
                    InspectItemName = d?.ItemName ?? s.InspectItemCode,
                    StdValue = s.StdValue,
                    UpperLimit = s.UpperLimit,
                    LowerLimit = s.LowerLimit,
                    Unit = s.Unit,
                    Equipment = s.Equipment
                });
            }
        }
        return Json(0, null, rows.OrderBy(r => r.InspectItemCode).ThenBy(r => r.ItemCode).ToList());
    }

    /// <summary>尺寸规格维护统计（Doc/18 §4.3）。</summary>
    /// <returns>统计条数据。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Stats()
    {
        var items = ItemMaster.FindAll().Where(m => m.Enable).ToList();
        var specsByItem = ItemDimensionSpec.FindAll().Where(s => s.Enable != false)
            .GroupBy(s => s.ItemCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var planApplicable = InspectPlanLine.FindAll().Where(l => l.IsApplicable != false && l.Category == InspectPlan.CategoryDimension)
            .GroupBy(l => l.PlanId).ToDictionary(g => g.Key, g => g.Count());

        var withFamily = 0;
        var incomplete = 0;
        foreach (var item in items)
        {
            if (item.SpecFamilyId <= 0) continue;
            withFamily++;

            var planId = InspectPlan.ResolvePlanId(item, InspectPlan.CategoryDimension);
            if (planId <= 0) continue;
            planApplicable.TryGetValue(planId, out var applicable);
            specsByItem.TryGetValue(item.ItemCode, out var specCount);
            if (applicable > specCount) incomplete++;
        }

        return Json(0, null, new DimensionSpecStatsDto
        {
            WithSpecFamily = withFamily,
            EnabledItems = items.Count,
            IncompleteItems = incomplete
        });
    }
}
