using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NewLife.Cube;
using NewLife.IQC.Entities;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
using NewLife.IQC.Contracts;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Reporting;
using NewLife.IQC.Web.Security;

namespace NewLife.IQC.Web.Controllers.Api;

/// <summary>
/// 料号尺寸规格维护接口（Doc/14）：长表模板下载与 Excel 导入。
/// </summary>
/// <remarks>
/// 上传的是长表——一行 = 一料号一测量项；业务校验与落库全部在
/// <see cref="DimensionSpecImportService"/>，本控制器只做文件与结果形态转换。
/// 权限要求 <see cref="IqcPermission.ConfigurePlan"/>（QE / 主管）。
/// </remarks>
[ApiController]
[EntityAuthorize]
[Menu(0, false)]
[Route("api/dimension-spec")]
public class DimensionSpecController : ControllerBase
{
    private const Int64 MaxFileBytes = 10 * 1024 * 1024; // 10MB
    private readonly DimensionSpecImportService _importer = new();
    private readonly DimensionSpecCopyService _copier = new();
    private readonly DimensionSpecQuickService _quick = new();
    private readonly ILogger<DimensionSpecController> _logger;

    /// <summary>构造控制器。</summary>
    public DimensionSpecController(ILogger<DimensionSpecController> logger = null) => _logger = logger;

    /// <summary>下载长表 Excel 模板（含表头、示例行、填写说明）。</summary>
    /// <returns>xlsx 文件。</returns>
    [HttpGet("template")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public IActionResult Template()
    {
        var bytes = DimensionSpecExcel.BuildTemplate();
        var name = $"IQC-尺寸规格导入模板-{DateTime.Now:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }

    /// <summary>
    /// 列出可作为复制源的料号（已有规格行），供后台页面下拉选择。
    /// </summary>
    /// <returns>按料号排序的源料号摘要。</returns>
    [HttpGet("sources")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<List<DimensionSpecSourceDto>> Sources()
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
        return Ok(list.OrderBy(e => e.ItemCode).ToList());
    }

    /// <summary>
    /// 取指定料号的规格行，供「从料号复制」页勾选要复制的项目。
    /// </summary>
    /// <param name="itemCode">源料号。</param>
    /// <returns>规格行列表；料号为空返回 400。</returns>
    [HttpGet("rows")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<List<DimensionSpecSourceRowDto>> Rows([FromQuery] String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode))
            return BadRequest(new ApiError { Code = 400, Message = "itemCode 不能为空" });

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

        return Ok(list);
    }

    /// <summary>
    /// 导出指定料号的现有规格为长表 xlsx（方案 D：导出 → 改料号/数值 → 再导入）。
    /// </summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>xlsx 文件；料号无规格返回 404。</returns>
    [HttpGet("export")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public IActionResult Export([FromQuery] String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode))
            return BadRequest(new ApiError { Code = 400, Message = "itemCode 不能为空" });

        var specs = ItemDimensionSpec.FindAllByItemCode(itemCode.Trim());
        if (specs.Count == 0)
            return NotFound(new ApiError { Code = 404, Message = $"料号 {itemCode} 没有可导出的规格" });

        var bytes = DimensionSpecExcel.BuildForItem(itemCode.Trim(), specs);
        var name = $"IQC-尺寸规格-{itemCode.Trim()}-{DateTime.Now:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
    }

    /// <summary>
    /// 从源料号复制规格到多个目标料号（可勾选项目、可选冲突策略、可连带测量模板）。
    /// </summary>
    /// <param name="dto">复制请求。</param>
    /// <returns>复制结果；校验失败或 Error 策略命中冲突返回 400。</returns>
    [HttpPost("copy")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<DimensionSpecCopyResultDto> Copy([FromBody] DimensionSpecCopyDto dto)
    {
        if (dto == null || String.IsNullOrWhiteSpace(dto.SourceItemCode) || String.IsNullOrWhiteSpace(dto.TargetItemCodes))
            return BadRequest(new ApiError { Code = 400, Message = "源料号与目标料号都不能为空" });

        if (!Enum.TryParse<DimensionSpecConflictStrategy>(dto.Strategy, true, out var strategy))
            return BadRequest(new ApiError { Code = 400, Message = $"冲突策略 {dto.Strategy} 非法（Overwrite / Skip / Error）" });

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
        return result.Success ? Ok(response) : BadRequest(response);
    }

    /// <summary>
    /// 上传长表 Excel 并导入。任一行校验失败返回 400 + 错误行清单，整批不落库。
    /// </summary>
    /// <param name="file">multipart/form-data 中的 xlsx 文件（表单字段名 file）。</param>
    /// <returns>导入结果；结构错误（无工作表/表头缺失）返回 400。</returns>
    [HttpPost("import")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<DimensionSpecImportResultDto> Import(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new ApiError { Code = 400, Message = "请选择要导入的 Excel 文件" });
        if (file.Length > MaxFileBytes)
            return BadRequest(new ApiError { Code = 400, Message = "Excel 文件不能超过 10MB" });

        var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
        if (ext != ".xlsx")
            return BadRequest(new ApiError { Code = 400, Message = "仅支持 .xlsx 格式（模板即为 .xlsx）" });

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
            return BadRequest(new ApiError { Code = 400, Message = $"Excel 读取失败：{ex.Message}" });
        }

        try
        {
            var result = _importer.Import(rows, CurrentUserAccessor.GetOperatorName(HttpContext));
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
            return result.Success ? Ok(dto) : BadRequest(dto);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "尺寸规格导入落库失败");
            return BadRequest(new ApiError { Code = 400, Message = $"导入失败：{ex.Message}" });
        }
    }

    /// <summary>
    /// 就地补录（Doc/18 P2）：质检员在检验录入页遇到缺规格测量项时，查图纸当场录入标准值/公差，
    /// 落规格表永久复用；可顺带把料号归入规格族（决定测量模板来源）。
    /// </summary>
    /// <param name="dto">补录请求（一次补齐一个料号的全部缺项）。</param>
    /// <returns>补录结果；任一行校验失败返回 400 + 错误清单，整批不落库。</returns>
    /// <remarks>
    /// 权限用「录入检验结果」而非「配置方案」：补录是检验动作的一部分（现场查图纸、当场录入），
    /// 质检员没有后台配置权限也应能补。落库与 ChangeLog 全在 <see cref="DimensionSpecQuickService"/>。
    /// </remarks>
    [HttpPost("quick")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<DimensionSpecQuickResultDto> Quick([FromBody] DimensionSpecQuickDto dto)
    {
        if (dto == null) return BadRequest(new ApiError { Code = 400, Message = "请求体不能为空" });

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
        return result.Success ? Ok(response) : BadRequest(response);
    }

    /// <summary>启用中的规格族清单（就地补录面板「归入规格族」下拉数据源）。</summary>
    [HttpGet("spec-families")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<List<SpecFamilyOptionDto>> SpecFamilies()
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
        return Ok(list);
    }

    /// <summary>同规格族其他料号的已录规格（Doc/18 P3 参考，同系列图纸相近，作参照不作默认）。</summary>
    /// <param name="specFamilyId">规格族 Id（必填）。</param>
    /// <param name="excludeItemCode">排除的料号（通常传当前料号）。</param>
    /// <returns>按料号分组的规格行；规格族无效返回 400。</returns>
    [HttpGet("family-reference")]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult<List<DimensionSpecFamilyRowDto>> FamilyReference(
        [FromQuery] Int32 specFamilyId, [FromQuery] String excludeItemCode)
    {
        if (specFamilyId <= 0)
            return BadRequest(new ApiError { Code = 400, Message = "specFamilyId 不能为空" });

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
        return Ok(rows.OrderBy(r => r.InspectItemCode).ThenBy(r => r.ItemCode).ToList());
    }

    /// <summary>尺寸规格维护统计（Doc/18 §4.3 统计条：已归规格族 / 已启用 / 规格不全）。</summary>
    [HttpGet("stats")]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult<DimensionSpecStatsDto> Stats()
    {
        var items = ItemMaster.FindAll().Where(m => m.Enable).ToList();
        var specsByItem = ItemDimensionSpec.FindAll().Where(s => s.Enable != false)
            .GroupBy(s => s.ItemCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        // 各方案适用测量项数（统计口径：归了规格族的料号按其测量模板槽位数比对）
        var planApplicable = InspectPlanLine.FindAll().Where(l => l.IsApplicable != false && l.Category == InspectPlan.CategoryDimension)
            .GroupBy(l => l.PlanId).ToDictionary(g => g.Key, g => g.Count());

        var withFamily = 0;
        var incomplete = 0;
        foreach (var item in items)
        {
            if (item.SpecFamilyId <= 0) continue;
            withFamily++;

            // 规格不全：归了规格族，且其测量模板适用测量项数 > 该料号已有启用规格行数
            var planId = InspectPlan.ResolvePlanId(item, InspectPlan.CategoryDimension);
            if (planId <= 0) continue;
            planApplicable.TryGetValue(planId, out var applicable);
            specsByItem.TryGetValue(item.ItemCode, out var specCount);
            if (applicable > specCount) incomplete++;
        }

        return Ok(new DimensionSpecStatsDto
        {
            WithSpecFamily = withFamily,
            EnabledItems = items.Count,
            IncompleteItems = incomplete
        });
    }
}
