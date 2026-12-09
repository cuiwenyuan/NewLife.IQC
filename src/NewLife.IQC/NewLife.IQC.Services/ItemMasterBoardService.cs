using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;

namespace NewLife.IQC.Services;

/// <summary>料号维护页数据服务（Doc/13 §5.2）：当页料号、分类与模板选项、槽位标题解析、启停。</summary>
/// <remarks>
/// <para>2026-12-09 从 <c>Areas/Basics/ItemMasterController</c> 下沉（《22》D2）：控制器只做 HTTP 与
/// 统一响应，分页取数、三槽位两级解析、缓存清理都在本服务。</para>
/// <para>「能否绑定模板」由控制器按权限位算好传入——安全上下文不属服务层职责。</para>
/// </remarks>
public class ItemMasterBoardService
{
    /// <summary>取料号当页与选项数据。</summary>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">页大小。</param>
    /// <param name="keyword">关键字，按 料号 / 名称 / 分类名 模糊。</param>
    /// <param name="onlyUncategorized">只看未分类。</param>
    /// <param name="onlyMissingVisual">只看缺外观模板。</param>
    /// <param name="canBindPlans">当前用户能否绑定料号级模板。</param>
    /// <returns>当页料号 + 总数与两个缺口计数 + 选项。</returns>
    /// <remarks>
    /// 方案标题按「料号例外 → 分类默认」两级解析后回带：料号上的槽位可能指向已冻结/停用的历史版本，
    /// 前端拿「已发布候选池」反查会显示成 <c>#123</c>。三个字典一次查完，避免每行 3 次 <c>FindById</c> 的 N+1。
    /// </remarks>
    public ItemMasterBoardDto Load(
        Int32 pageIndex,
        Int32 pageSize,
        String keyword,
        Boolean onlyUncategorized,
        Boolean onlyMissingVisual,
        Boolean canBindPlans)
    {
        var items = ItemMaster.Finder.SearchPaged(keyword, onlyUncategorized, onlyMissingVisual, 0, pageIndex, pageSize, out var total);

        var allPlans = InspectPlan.FindAll();
        var planTitles = allPlans.ToDictionary(e => e.Id, e => e.Title);
        var categoryPlans = ItemCategory.FindAll()
            .ToDictionary(e => e.Id, e => (Visual: e.DefaultVisualPlanId, Dimension: e.DefaultDimensionPlanId, Function: e.DefaultFunctionPlanId));

        String SlotTitle(ItemMaster item, Int32 own, Int32 categoryDefault)
        {
            var planId = own > 0 ? own : categoryDefault;
            if (planId <= 0) return String.Empty;
            return planTitles.TryGetValue(planId, out var title) ? title : $"方案#{planId}";
        }

        return new ItemMasterBoardDto
        {
            Items = items.Select(e => new ItemMasterBoardItemDto
            {
                Id = e.Id,
                ItemCode = e.ItemCode,
                ItemName = e.ItemName,
                Specification = e.Specification,
                Unit = e.Unit,
                DefaultSupplierCode = e.DefaultSupplierCode,
                ItemGroup = e.ItemGroup,
                CategoryId = e.CategoryId,
                CategoryName = e.CategoryName,
                DefaultVisualPlanId = e.DefaultVisualPlanId,
                DefaultDimensionPlanId = e.DefaultDimensionPlanId,
                DefaultFunctionPlanId = e.DefaultFunctionPlanId,
                VisualPlanTitle = SlotTitle(e, e.DefaultVisualPlanId, categoryPlans.TryGetValue(e.CategoryId, out var cp) ? cp.Visual : 0),
                DimensionPlanTitle = SlotTitle(e, e.DefaultDimensionPlanId, categoryPlans.TryGetValue(e.CategoryId, out var cp2) ? cp2.Dimension : 0),
                FunctionPlanTitle = SlotTitle(e, e.DefaultFunctionPlanId, categoryPlans.TryGetValue(e.CategoryId, out var cp3) ? cp3.Function : 0),
                Enable = e.Enable
            }).ToList(),
            TotalCount = total,
            PageIndex = pageIndex,
            PageSize = pageSize,
            UncategorizedCount = ItemMaster.Finder.CountUncategorized(),
            MissingVisualCount = ItemMaster.Finder.CountMissingVisual(),
            Categories = ItemCategory.Finder.FindAllEnabled()
                .Select(e => new ItemMasterCategoryOptionDto { Id = e.Id, Name = e.Name }).ToList(),
            Plans = PlanCatalogService.From(allPlans).ToList(),
            CanBindPlans = canBindPlans
        };
    }

    /// <summary>停用/启用料号，并清掉方案绑定缓存。</summary>
    /// <param name="id">料号记录 Id。</param>
    /// <param name="enable">目标状态。</param>
    /// <returns>料号存在并已更新返回 true；不存在返回 false（由控制器映射 404）。</returns>
    /// <remarks>停用会改变「料号例外 → 分类默认」的解析结果，因此必须紧接着清缓存，否则后续建单读到旧绑定。</remarks>
    public Boolean SetEnabled(Int32 id, Boolean enable)
    {
        var item = ItemMaster.FindById(id);
        if (item == null) return false;

        item.Enable = enable;
        item.Update();
        PlanBindingService.ClearCaches();
        return true;
    }
}
