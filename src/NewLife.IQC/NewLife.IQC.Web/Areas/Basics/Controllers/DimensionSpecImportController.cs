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
/// 要 <see cref="IqcPermission.ConfigurePlan"/>；检验现场动作（就地补录/产品分类）要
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

    /// <summary>按关键字搜索可作为复制源的料号（远程搜索，最多 50 条）。</summary>
    /// <param name="keyword">关键字：料号 / 名称 / 尺寸模板标题（模糊，可空 = 取前 take 条）。</param>
    /// <param name="take">最多返回条数，缺省 50、上限 200。</param>
    /// <returns><c>{ items, total }</c>；<c>total</c> 是命中总数，用于提示「共 N 个源料号」。</returns>
    /// <remarks>
    /// <para>2026-12-09 改为远程搜索：原实现把「所有已配规格的料号」一次性塞进下拉，
    /// 料号到数千条时下拉本身就卡；现在前端输入才查、最多 50 条。</para>
    /// <para>同时消掉 N+1：原先每个料号调 <c>InspectPlan.ResolvePlanId</c>（内含分类查询）再 <c>FindById</c>，
    /// 是 2N 次往返；现在固定 3 条查询（方案字典、分类字典、料号字典）+ 一次规格分组。</para>
    /// </remarks>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Sources([FromQuery] String keyword = null, [FromQuery] Int32 take = DefaultPageSize)
    {
        if (take <= 0) take = DefaultPageSize;
        if (take > MaxPageSize) take = MaxPageSize;

        var plans = InspectPlan.FindAll().ToDictionary(e => e.Id, e => $"{e.PlanCode} v{e.Version}");
        var categoryPlans = ItemCategory.FindAll().ToDictionary(e => e.Id, e => e.DefaultDimensionPlanId);
        var items = ItemMaster.FindAll().ToDictionary(e => e.ItemCode, StringComparer.OrdinalIgnoreCase);

        var key = keyword?.Trim();
        var list = new List<DimensionSpecSourceDto>();
        var total = 0;
        foreach (var g in ItemDimensionSpec.FindAll().Where(e => e.Enable != false)
                     .GroupBy(e => e.ItemCode, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(e => e.Key, StringComparer.OrdinalIgnoreCase))
        {
            items.TryGetValue(g.Key, out var item);

            // 尺寸模板取「料号例外 → 分类默认」两级解析；与 InspectPlan.ResolvePlanId 同口径，只是不查库
            var planId = item?.DefaultDimensionPlanId ?? 0;
            if (planId <= 0 && item != null && item.CategoryId > 0 && categoryPlans.TryGetValue(item.CategoryId, out var categoryPlan)) planId = categoryPlan;
            var planTitle = planId > 0 && plans.TryGetValue(planId, out var title) ? title : null;

            if (!key.IsNullOrEmpty())
            {
                var hit = g.Key.Contains(key, StringComparison.OrdinalIgnoreCase)
                    || (item?.ItemName != null && item.ItemName.Contains(key, StringComparison.OrdinalIgnoreCase))
                    || (planTitle != null && planTitle.Contains(key, StringComparison.OrdinalIgnoreCase));
                if (!hit) continue;
            }

            total++;
            if (list.Count >= take) continue;

            list.Add(new DimensionSpecSourceDto
            {
                ItemCode = g.Key,
                ItemName = item?.ItemName,
                SpecCount = g.Count(),
                DimensionPlanTitle = planTitle
            });
        }

        return Json(0, null, new { Items = list, Total = total });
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
        var list = ItemDimensionSpec.Finder.FindAllByItemCode(itemCode.Trim()).Select(s =>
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

        var specs = ItemDimensionSpec.Finder.FindAllByItemCode(itemCode.Trim());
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
            CategoryId = dto.CategoryId,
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
            CategoryBound = result.CategoryBound,
            Errors = result.Errors
        };
        return Json(result.Success ? 0 : 400, result.Message, response);
    }

    /// <summary>启用中的产品分类清单（补录面板「补产品分类」下拉数据源）。</summary>
    /// <returns>分类选项。</returns>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.EnterResult)]
    public ActionResult Categories()
    {
        var dict = InspectPlan.FindAll().ToDictionary(p => p.Id, p => $"{p.PlanCode} v{p.Version}");
        var list = ItemCategory.Finder.FindAllEnabled()
            .Select(c => new CategoryOptionDto
            {
                Id = c.Id,
                Name = c.Name,
                DimensionPlanTitle = c.DefaultDimensionPlanId > 0 && dict.TryGetValue(c.DefaultDimensionPlanId, out var t) ? t : null
            }).ToList();
        return Json(0, null, list);
    }

    /// <summary>尺寸规格维护统计（Doc/18 §4.3）。</summary>
    /// <returns>统计条数据。</returns>
    /// <remarks>
    /// 2026-12-09 二次巡检：旧实现把料号表、规格表、方案明细表三张全表读进内存再 GroupBy。
    /// 现在两个总数走 SQL <c>FindCount</c>，缺口对照只查「已分类且有模板」的料号，
    /// 规格行/方案明细也按料号与方案 Id 集合过滤后再分组——三张表都不再整表返回。
    /// </remarks>
    [HttpGet]
    [EntityAuthorize]
    [IqcPermission(IqcPermission.ConfigurePlan)]
    public ActionResult Stats()
    {
        var enabledItems = ItemMaster.Finder.CountEnabled();
        var withCategory = ItemMaster.Finder.CountEnabledWithCategory();

        // 分类默认模板一次预载（分类只有几十条），把「某个分类有没有默认尺寸模板」转成 SQL IN 条件
        var categoryPlans = ItemCategory.FindAll().ToDictionary(e => e.Id, e => e.DefaultDimensionPlanId);
        var categoryIdsWithPlan = categoryPlans.Where(e => e.Value > 0).Select(e => e.Key).ToList();
        var candidates = ItemMaster.Finder.FindDimensionCandidates(categoryIdsWithPlan);

        var stats = new DimensionSpecStatsDto
        {
            WithCategory = withCategory,
            EnabledItems = enabledItems,
            IncompleteItems = 0
        };
        if (candidates.Count == 0) return Json(0, null, stats);

        // 两级解析口径：料号例外 > 分类默认；与 InspectPlan.ResolvePlanId 一致
        Int32 PlanId(ItemMaster item)
        {
            if (item.DefaultDimensionPlanId > 0) return item.DefaultDimensionPlanId;
            return item.CategoryId > 0 && categoryPlans.TryGetValue(item.CategoryId, out var plan) ? plan : 0;
        }

        var planIds = candidates.Select(PlanId).Where(id => id > 0).Distinct().ToList();
        var itemCodes = candidates.Select(e => e.ItemCode).Where(e => !e.IsNullOrEmpty())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var planApplicable = InspectPlanLine.Finder.CountApplicableDimensionByPlans(planIds);
        var specsByItem = ItemDimensionSpec.Finder.CountEnabledByItemCodes(itemCodes);

        var incomplete = 0;
        foreach (var item in candidates)
        {
            var planId = PlanId(item);
            if (planId <= 0) continue;
            planApplicable.TryGetValue(planId, out var applicable);
            specsByItem.TryGetValue(item.ItemCode, out var specCount);
            if (applicable > specCount) incomplete++;
        }

        stats.IncompleteItems = incomplete;
        return Json(0, null, stats);
    }
}
