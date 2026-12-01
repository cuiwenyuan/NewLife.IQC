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
/// 料号尺寸规格维护接口（Doc/20）：长表模板下载与 Excel 导入。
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

        var dict = InspectItemDict.FindAll().ToDictionary(e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);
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
}
