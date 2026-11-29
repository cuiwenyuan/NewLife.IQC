using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NewLife.Cube;
using NewLife.IQC.Services;
using NewLife.IQC.Web.Dtos;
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
            using var ms = new MemoryStream();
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
            var dto = new DimensionSpecImportResultDto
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
