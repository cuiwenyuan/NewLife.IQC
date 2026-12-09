using System;
using System.Collections.Generic;
using System.Linq;
using NewLife;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;

namespace NewLife.IQC.Services;

/// <summary>
/// 产品分类维护服务（Doc/13 v2.0）：分类 CRUD、冗余名级联、默认模板绑定与料号指派。
/// </summary>
/// <remarks>
/// <para>权限分层由 Web 层承担：分类增删改 = <c>EnterResult</c>，模板绑定 = <c>ConfigurePlan</c>；
/// 本服务只保证数据一致性，不感知登录态。</para>
/// <para>分类不允许物理删除——被料号引用后删除会留下悬空 CategoryId。前端只能停用。</para>
/// </remarks>
public partial class ItemCategoryService
{
    /// <summary>取全部分类（含停用），带料号数与模板标题。</summary>
    /// <returns>按排序号、名称排列的分类列表。</returns>
    /// <remarks>
    /// 方案标题与料号数都<b>批量预载</b>：原先每个分类要 3 次 <c>InspectPlan.FindById</c> 加 1 次
    /// <c>CountByCategoryId</c>，分类一多（几十个）就是上百次往返，页面打开明显发卡（2026-12-09 巡检）。
    /// 现在固定 3 条查询：分类表、方案表、料号表（料号按 CategoryId 分组计数，库侧一次扫完）。
    /// </remarks>
    public IList<ItemCategoryDto> GetAll()
    {
        var plans = InspectPlan.FindAll().ToDictionary(e => e.Id, e => $"{e.PlanCode} v{e.Version}");
        var counts = ItemMaster.FindAll().GroupBy(e => e.CategoryId).ToDictionary(g => g.Key, g => g.Count());

        String Title(Int32 planId)
        {
            if (planId <= 0) return String.Empty;
            return plans.TryGetValue(planId, out var title) ? title : $"方案#{planId}";
        }

        return ItemCategory.FindAll()
            .OrderBy(e => e.SortCode)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .Select(e => new ItemCategoryDto
            {
                Id = e.Id,
                Name = e.Name,
                DefaultVisualPlanId = e.DefaultVisualPlanId,
                DefaultDimensionPlanId = e.DefaultDimensionPlanId,
                DefaultFunctionPlanId = e.DefaultFunctionPlanId,
                VisualPlanTitle = Title(e.DefaultVisualPlanId),
                DimensionPlanTitle = Title(e.DefaultDimensionPlanId),
                FunctionPlanTitle = Title(e.DefaultFunctionPlanId),
                Remark = e.Remark,
                Enable = e.Enable,
                SortCode = e.SortCode,
                ItemCount = counts.TryGetValue(e.Id, out var n) ? n : 0
            })
            .ToList();
    }

    /// <summary>新建或改名分类；改名时级联刷新全部料号的 CategoryName 冗余列。</summary>
    /// <param name="dto">分类字段。</param>
    /// <returns>保存后的分类实体。</returns>
    /// <exception cref="IqcBusinessException">名称为空、重名或分类不存在。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public ItemCategory Save(ItemCategorySaveDto dto)
    {
        if (dto == null) throw new IqcBusinessException("请求内容不能为空");

        var name = dto.Name?.Trim();
        if (name.IsNullOrEmpty()) throw new IqcBusinessException("产品分类名称必填");

        var duplicated = ItemCategory.Finder.FindByName(name);
        if (duplicated != null && duplicated.Id != dto.Id)
            throw new IqcBusinessException($"产品分类「{name}」已存在，请换一个名称");

        var entity = dto.Id > 0
            ? ItemCategory.FindById(dto.Id) ?? throw new IqcBusinessException($"产品分类 {dto.Id} 不存在")
            : new ItemCategory();

        var oldName = entity.Name;
        entity.Name = name;
        entity.Remark = dto.Remark;
        entity.Enable = dto.Enable;
        entity.SortCode = dto.SortCode;
        entity.Save();

        // 改名级联：一次 UPDATE 刷全部料号（含软删行），避免列表/导出出现旧分类名
        if (!String.Equals(oldName, name, StringComparison.Ordinal) && dto.Id > 0)
            RefreshNamesFor(dto.Id, name);

        PlanBindingService.ClearCaches();
        return entity;
    }

    /// <summary>停用/启用分类（禁止物理删除）。</summary>
    /// <param name="id">分类 Id。</param>
    /// <param name="enable">目标状态。</param>
    /// <returns>保存后的分类实体。</returns>
    /// <exception cref="IqcBusinessException">分类不存在。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public ItemCategory SetEnable(Int32 id, Boolean enable)
    {
        var entity = ItemCategory.FindById(id) ?? throw new IqcBusinessException($"产品分类 {id} 不存在");
        entity.Enable = enable;
        entity.Update();
        PlanBindingService.ClearCaches();
        return entity;
    }

    /// <summary>设置分类的三张默认模板；0 = 清空该槽位（该类不检）。</summary>
    /// <param name="dto">绑定请求。</param>
    /// <returns>保存后的分类实体。</returns>
    /// <exception cref="IqcBusinessException">分类不存在，或模板未发布/停用/类别错配。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public ItemCategory BindPlans(ItemCategoryPlanDto dto)
    {
        if (dto == null || dto.Id <= 0) throw new IqcBusinessException("产品分类 Id 不能为空");

        var entity = ItemCategory.FindById(dto.Id) ?? throw new IqcBusinessException($"产品分类 {dto.Id} 不存在");
        var name = entity.Name;

        entity.DefaultVisualPlanId = ValidatePlan(dto.VisualPlanId, InspectPlan.CategoryVisual, name, "外观");
        entity.DefaultDimensionPlanId = ValidatePlan(dto.DimensionPlanId, InspectPlan.CategoryDimension, name, "尺寸");
        entity.DefaultFunctionPlanId = ValidatePlan(dto.FunctionPlanId, InspectPlan.CategoryFunction, name, "功能");
        entity.Update();

        PlanBindingService.ClearCaches();
        return entity;
    }

    /// <summary>把料号指派到产品分类（同时写冗余名）；0 = 取消分类。</summary>
    /// <param name="itemCode">料号。</param>
    /// <param name="categoryId">目标分类 Id。</param>
    /// <returns>保存后的料号实体。</returns>
    /// <exception cref="IqcBusinessException">料号不存在、分类不存在或已停用。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public ItemMaster AssignCategory(String itemCode, Int32 categoryId)
    {
        var item = ItemMaster.Finder.FindByCode(itemCode)
            ?? throw new IqcBusinessException($"料号 {itemCode} 不存在");

        if (categoryId <= 0)
        {
            item.CategoryId = 0;
            item.CategoryName = String.Empty;
        }
        else
        {
            var category = ItemCategory.FindById(categoryId)
                ?? throw new IqcBusinessException($"产品分类 {categoryId} 不存在");
            if (!category.Enable || category.Deleted > 0)
                throw new IqcBusinessException($"产品分类「{category.Name}」已停用，不能指派给料号");

            item.CategoryId = category.Id;
            item.CategoryName = category.Name;
        }

        item.Update();
        PlanBindingService.ClearCaches();
        return item;
    }

    /// <summary>重算全部料号的 CategoryName 冗余列（分类改名漏刷或手工改库后的修复动作）。</summary>
    /// <returns>实际变更数。</returns>
    public ItemCategoryRefreshResult RefreshAllNames()
    {
        var result = new ItemCategoryRefreshResult();
        var names = ItemCategory.FindAll().ToDictionary(e => e.Id, e => e.Name);

        foreach (var item in ItemMaster.FindAll())
        {
            var expected = names.TryGetValue(item.CategoryId, out var name) ? name : String.Empty;
            if (String.Equals(item.CategoryName, expected, StringComparison.Ordinal)) continue;

            item.CategoryName = expected;
            item.Update();
            result.Updated++;
        }

        PlanBindingService.ClearCaches();
        return result;
    }

    private static Int32 RefreshNamesFor(Int32 categoryId, String newName)
    {
        var changed = 0;
        foreach (var item in ItemMaster.Finder.FindAllByCategoryId(categoryId))
        {
            if (String.Equals(item.CategoryName, newName, StringComparison.Ordinal)) continue;
            item.CategoryName = newName;
            item.Update();
            changed++;
        }

        return changed;
    }

    private static Int32 ValidatePlan(Int32 planId, String category, String categoryName, String label)
    {
        if (planId <= 0) return 0;

        var plan = InspectPlan.FindById(planId)
            ?? throw new IqcBusinessException($"产品分类「{categoryName}」的{label}模板 #{planId} 不存在");
        if (plan.Status != PlanBindingService.StatusPublished || !plan.Enable)
            throw new IqcBusinessException($"产品分类「{categoryName}」的{label}模板（{plan.PlanCode} v{plan.Version}）未发布或已停用");
        if (!String.Equals(plan.Category, category, StringComparison.OrdinalIgnoreCase))
            throw new IqcBusinessException($"产品分类「{categoryName}」的{label}模板（{plan.PlanCode} v{plan.Version}）类别为 {plan.Category}，应为 {category}");

        return plan.Id;
    }

}

/// <summary>自建皮肤「料号维护」页的基础字段保存（模板绑定不在本方法内）。</summary>
public partial class ItemCategoryService
{
    /// <summary>新建或更新料号基础字段与产品分类。</summary>
    /// <param name="dto">表单提交体。</param>
    /// <returns>保存后的料号实体。</returns>
    /// <exception cref="IqcBusinessException">料号为空、重名或分类不存在/已停用。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public ItemMaster SaveItem(ItemMasterFormDto dto)
    {
        if (dto == null) throw new IqcBusinessException("请求内容不能为空");

        var code = dto.ItemCode?.Trim();
        if (code.IsNullOrEmpty()) throw new IqcBusinessException("料号必填");

        var entity = dto.Id > 0
            ? ItemMaster.FindById(dto.Id) ?? throw new IqcBusinessException($"料号记录 {dto.Id} 不存在")
            : ItemMaster.Finder.FindByCode(code) ?? new ItemMaster();

        var duplicated = ItemMaster.Finder.FindByCode(code);
        if (duplicated != null && duplicated.Id != entity.Id)
            throw new IqcBusinessException($"料号 {code} 已存在，不能重复新建");

        entity.ItemCode = code;
        entity.ItemName = dto.ItemName?.Trim() ?? code;
        entity.Specification = dto.Specification;
        entity.Unit = dto.Unit;
        entity.DefaultSupplierCode = dto.DefaultSupplierCode;
        entity.Enable = dto.Enable;

        if (dto.CategoryId <= 0)
        {
            entity.CategoryId = 0;
            entity.CategoryName = String.Empty;
        }
        else
        {
            var category = ItemCategory.FindById(dto.CategoryId)
                ?? throw new IqcBusinessException($"产品分类 {dto.CategoryId} 不存在");

            // 分类停用只阻止「新指派」：既有料号保持原分类时，改个名称/单位不能被停用状态连坐
            if (entity.CategoryId != category.Id && (!category.Enable || category.Deleted > 0))
                throw new IqcBusinessException($"产品分类「{category.Name}」已停用，不能指派给料号");

            entity.CategoryId = category.Id;
            entity.CategoryName = category.Name;
        }

        entity.Save();
        PlanBindingService.ClearCaches();
        return entity;
    }
}
