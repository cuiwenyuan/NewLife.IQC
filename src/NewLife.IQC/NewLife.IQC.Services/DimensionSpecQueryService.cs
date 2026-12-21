using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;

namespace NewLife.IQC.Services;

/// <summary>尺寸规格查询服务（Doc/14 / Doc/18）：源料号搜索、规格行、分类选项、维护统计。</summary>
/// <remarks>
/// <para>2026-12-09 从 <c>DimensionSpecImportController</c> 下沉（《22》D2）：控制器只保留 HTTP 形态、
/// 文件字节与统一响应，查询口径、两级模板解析、统计算法都在本服务。</para>
/// <para>两级解析口径（料号例外 → 分类默认）与 <see cref="PlanResolveService"/> 一致，但这里不逐料号查库：
/// 先一次预载方案字典与分类字典，再在内存解析，避免 N+1。</para>
/// </remarks>
public class DimensionSpecQueryService
{
    /// <summary>源料号搜索默认返回条数。</summary>
    /// <remarks>与列表页默认页大小同口径（50），前端下拉一屏即可看完。</remarks>
    public const Int32 DefaultTake = 50;

    /// <summary>源料号搜索返回条数上限。</summary>
    public const Int32 MaxTake = 200;

    /// <summary>按关键字搜索可作为复制源的料号（远程搜索）。</summary>
    /// <param name="keyword">关键字：料号 / 名称 / 尺寸模板标题（模糊，可空 = 取前 take 条）。</param>
    /// <param name="take">最多返回条数，缺省 50、上限 200。</param>
    /// <returns>当页源料号与命中总数。</returns>
    /// <remarks>
    /// 固定 3 条查询（方案字典、分类字典、料号字典）+ 一次规格分组；
    /// 不使用逐料号 <c>ResolvePlanId</c>（内含分类查询），否则是 2N 次往返。
    /// </remarks>
    public DimensionSpecSourcePage SearchSources(String keyword, Int32 take)
    {
        if (take <= 0) take = DefaultTake;
        if (take > MaxTake) take = MaxTake;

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

            if (!String.IsNullOrEmpty(key))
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

        return new DimensionSpecSourcePage { Items = list, Total = total };
    }

    /// <summary>取指定料号的规格行，供勾选复制项目。</summary>
    /// <param name="itemCode">源料号。</param>
    /// <returns>按检验项目编码升序的规格行；料号为空时返回空列表。</returns>
    public IList<DimensionSpecSourceRowDto> GetRows(String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode)) return [];

        var code = itemCode.Trim();
        var dict = InspectItem.FindAll().ToDictionary(e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);
        return ItemDimensionSpec.Finder.FindAllByItemCode(code).Select(s =>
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
    }

    /// <summary>取指定料号的规格实体（导出用：文件构建仍留在 Web）。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>规格实体列表；料号为空时返回空列表。</returns>
    public IList<ItemDimensionSpec> GetSpecs(String itemCode)
        => String.IsNullOrWhiteSpace(itemCode) ? [] : ItemDimensionSpec.Finder.FindAllByItemCode(itemCode.Trim());

    /// <summary>料号页「尺寸规格」抽屉的维护清单（Doc/14 §7.1）。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>模板适用项 + 已配值；未配尺寸模板时 <c>NoTemplate=true</c>、只剩模板外历史行。</returns>
    /// <remarks>
    /// <para>模板侧口径来自 <see cref="PlanResolveService.FindDimensionTemplateItems"/>，
    /// 与「缺规格预检」同源，避免维护清单与建单提示各说各话。</para>
    /// <para>主查询两条（模板解析 + 规格行），检验项目字典一次预载；
    /// 不按模板行数逐行查规格，也不按模板外残留行逐行查字典。</para>
    /// </remarks>
    /// <exception cref="IqcBusinessException">料号为空或不存在、尺寸模板未发布/已停用/类别错配。</exception>
    public DimensionSpecMaintenanceDto BuildMaintenance(String itemCode)
    {
        var template = new PlanResolveService().FindDimensionTemplateItems(itemCode);
        var specs = ItemDimensionSpec.Finder.FindAllByItemCode(template.ItemCode).ToDictionary(
            e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);
        // 模板外历史行可能很多：检验项目字典一次预载，避免每行一次 FindByInspectItemCode。
        var inspectItems = InspectItem.FindAll().ToDictionary(e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);

        var result = new DimensionSpecMaintenanceDto
        {
            ItemCode = template.ItemCode,
            ItemName = template.ItemName,
            CategoryId = template.CategoryId,
            DimensionPlanTitle = template.DimensionPlanTitle,
            NoTemplate = template.NoTemplate
        };

        var seen = new HashSet<String>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in template.Items)
        {
            specs.TryGetValue(item.InspectItemCode, out var spec);
            result.Rows.Add(ToRow(item.InspectItemCode, item.ItemName, true, spec, item.Equipment, item.ReferenceValue));
            seen.Add(item.InspectItemCode);
        }

        // 模板外已配行：模板改版或早期误配的残留，仍给入口改值（否则这些数据只能走后台 Excel）
        foreach (var spec in specs.Values.Where(e => seen.Add(e.InspectItemCode))
                     .OrderBy(e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase))
        {
            inspectItems.TryGetValue(spec.InspectItemCode, out var dict);
            result.Rows.Add(ToRow(spec.InspectItemCode, dict?.ItemName ?? spec.InspectItemCode, false, spec,
                dict?.Equipment, dict?.ReferenceValue));
        }

        return result;
    }

    /// <summary>把「模板项 + 规格行」合成一行维护清单。</summary>
    /// <param name="code">检验项目编码。</param>
    /// <param name="itemName">项目名称。</param>
    /// <param name="inTemplate">是否属于当前生效模板。</param>
    /// <param name="spec">已配规格行（null = 待录入）。</param>
    /// <param name="equipment">未配时的检具提示（模板侧字典/明细）。</param>
    /// <param name="referenceValue">未配时的参考值提示。</param>
    /// <returns>维护行；未配行只带提示字段。</returns>
    private static DimensionSpecMaintenanceRowDto ToRow(String code, String itemName, Boolean inTemplate,
        ItemDimensionSpec spec, String equipment, String referenceValue)
    {
        var row = new DimensionSpecMaintenanceRowDto
        {
            InspectItemCode = code,
            ItemName = itemName,
            InTemplate = inTemplate,
            Equipment = equipment,
            ReferenceValue = referenceValue
        };
        if (spec == null) return row;

        row.Configured = true;
        row.Enable = spec.Enable;
        row.StdValue = spec.StdValue;
        row.UpperDeviation = spec.UpperDeviation;
        row.LowerDeviation = spec.LowerDeviation;
        row.UpperLimit = spec.UpperLimit;
        row.LowerLimit = spec.LowerLimit;
        row.DecimalPlaces = spec.DecimalPlaces;
        row.Unit = spec.Unit;
        if (!String.IsNullOrEmpty(spec.Equipment)) row.Equipment = spec.Equipment;
        if (!String.IsNullOrEmpty(spec.ReferenceValue)) row.ReferenceValue = spec.ReferenceValue;

        return row;
    }

    /// <summary>启用中的产品分类清单（就地补录面板「补产品分类」下拉数据源）。</summary>
    /// <returns>分类选项，带默认尺寸模板标题。</returns>
    public IList<CategoryOptionDto> GetCategoryOptions()
    {
        var plans = InspectPlan.FindAll().ToDictionary(p => p.Id, p => $"{p.PlanCode} v{p.Version}");
        return ItemCategory.Finder.FindAllEnabled()
            .Select(c => new CategoryOptionDto
            {
                Id = c.Id,
                Name = c.Name,
                DimensionPlanTitle = c.DefaultDimensionPlanId > 0 && plans.TryGetValue(c.DefaultDimensionPlanId, out var t) ? t : null
            }).ToList();
    }

    /// <summary>尺寸规格维护统计（Doc/18 §4.3）。</summary>
    /// <returns>统计条数据。</returns>
    /// <remarks>
    /// 两个总数走 SQL <c>FindCount</c>；缺口对照只查「已分类且有模板」的料号，
    /// 规格行与会用到的方案明细也按集合过滤后再分组——三张业务表都不再整表返回。
    /// </remarks>
    public DimensionSpecStatsDto BuildStats()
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
        if (candidates.Count == 0) return stats;

        // 两级解析口径：料号例外 > 分类默认；与 InspectPlan.ResolvePlanId 一致
        Int32 PlanId(ItemMaster item)
        {
            if (item.DefaultDimensionPlanId > 0) return item.DefaultDimensionPlanId;
            return item.CategoryId > 0 && categoryPlans.TryGetValue(item.CategoryId, out var plan) ? plan : 0;
        }

        var planIds = candidates.Select(PlanId).Where(id => id > 0).Distinct().ToList();
        var itemCodes = candidates.Select(e => e.ItemCode).Where(e => !String.IsNullOrEmpty(e))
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
        return stats;
    }
}
