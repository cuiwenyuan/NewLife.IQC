using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>料号在三张分类模板上的已发布解析结果。</summary>
public class EffectivePlanSet
{
    /// <summary>外观模板；null 表示该类不检。</summary>
    public InspectPlan Visual { get; set; }

    /// <summary>功能模板；null 表示该类不检。</summary>
    public InspectPlan Function { get; set; }

    /// <summary>测量模板；null 表示该类不检。</summary>
    public InspectPlan Dimension { get; set; }

    /// <summary>按「外观 → 测量 → 功能」返回非空模板。</summary>
    public IEnumerable<InspectPlan> Ordered()
    {
        if (Visual != null) yield return Visual;
        if (Dimension != null) yield return Dimension;
        if (Function != null) yield return Function;
    }

    /// <summary>取任一非空模板，用于兼容旧的单数 PlanId/PlanVersion 快照字段。</summary>
    public InspectPlan Primary => Visual ?? Dimension ?? Function;
}

/// <summary>
/// 分类模板解析：料号例外指针 &gt; 族默认指针 &gt; 0（该类不检），并把三份明细汇总成一份完整检验方案。
/// </summary>
/// <remarks>规则见 <c>Doc/19-分类模板与族复用详细设计.md</c> §2.5、§3。</remarks>
public class PlanResolveService
{
    /// <summary>按料号解析三张已发布的分类模板。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>三槽位解析结果。</returns>
    /// <exception cref="IqcBusinessException">料号不存在、模板未发布/停用/类别错配，或未配置任何模板。</exception>
    public EffectivePlanSet FindEffectivePlans(String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode)) throw new IqcBusinessException("料号不能为空");

        var item = ItemMaster.FindByItemCode(itemCode.Trim())
            ?? throw new IqcBusinessException($"料号 {itemCode} 不存在，无法解析检验方案模板");

        var result = new EffectivePlanSet
        {
            Visual = Resolve(item, InspectPlan.CategoryVisual, "外观模板", item.DefaultVisualPlanId, "产品族"),
            Function = Resolve(item, InspectPlan.CategoryFunction, "功能模板", item.DefaultFunctionPlanId, "产品族"),
            Dimension = Resolve(item, InspectPlan.CategoryDimension, "测量模板", item.DefaultDimensionPlanId, "规格族")
        };

        if (result.Primary == null)
            throw new IqcBusinessException($"料号 {itemCode} 未配置任何已发布的分类检验模板，请先在对应族或料号上绑定外观/测量/功能模板");

        return result;
    }

    /// <summary>按料号汇总三张分类模板的适用明细（外观 → 测量 → 功能）。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>汇总后的方案明细；测量项的标准值/公差来自料号尺寸规格表（Doc/20）。</returns>
    /// <exception cref="IqcBusinessException">同类别同项目码重复，或测量项缺少料号规格时中断。</exception>
    public IList<InspectPlanItem> FindEffectiveItems(String itemCode)
    {
        var plans = FindEffectivePlans(itemCode);
        var result = new List<InspectPlanItem>();
        var seen = new HashSet<String>(StringComparer.OrdinalIgnoreCase);

        // 测量项规格一次性查出，避免逐项 FindBy（走缓存但 3000 料号×11 项仍应批量）
        var specs = ItemDimensionSpec.FindAllByItemCode(itemCode).ToDictionary(
            e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);
        var missing = new List<String>();

        foreach (var plan in plans.Ordered())
        {
            foreach (var item in InspectPlanItem.FindAllApplicable(plan.Id))
            {
                var category = String.IsNullOrEmpty(item.Category) ? plan.Category : item.Category;
                var key = category + "|" + item.InspectItemCode;
                if (!seen.Add(key))
                    throw new IqcBusinessException($"模板汇总冲突：类别 {category} 的检验项目 {item.InspectItemCode} 在多个模板中重复（方案 {plan.PlanCode} v{plan.Version}），已中断建单");

                // 测量项：标准值按料号规格覆盖；缺规格不静默用 0（0 会被判为无上下限、误判合格）
                if (category == InspectPlan.CategoryDimension)
                {
                    if (!specs.TryGetValue(item.InspectItemCode, out var spec) || spec.Enable == false)
                    {
                        var dict = InspectItemDict.FindByInspectItemCode(item.InspectItemCode);
                        missing.Add($"{item.InspectItemCode}（{dict?.ItemName ?? item.InspectItemCode}）");
                        continue;
                    }

                    item.StdValue = spec.StdValue;
                    item.UpperDeviation = spec.UpperDeviation;
                    item.LowerDeviation = spec.LowerDeviation;
                    item.UpperLimit = spec.UpperLimit;
                    item.LowerLimit = spec.LowerLimit;
                    item.Unit = spec.Unit;
                    item.DecimalPlaces = spec.DecimalPlaces;
                    item.IncludeUpper = spec.IncludeUpper;
                    item.IncludeLower = spec.IncludeLower;
                    if (!String.IsNullOrEmpty(spec.Equipment)) item.Equipment = spec.Equipment;
                    if (!String.IsNullOrEmpty(spec.ReferenceValue)) item.ReferenceValue = spec.ReferenceValue;
                }

                result.Add(item);
            }
        }

        if (missing.Count > 0)
            throw new IqcBusinessException($"料号 {itemCode} 缺少 {missing.Count} 项尺寸规格：{String.Join("、", missing)}；请在「尺寸规格」页导入后重试（不按 0 判定）");

        return result;
    }

    private static InspectPlan Resolve(ItemMaster item, String category, String label, Int32 overrideId, String familyLabel)
    {
        var id = overrideId > 0 ? overrideId : InspectPlan.ResolvePlanId(new ItemMaster
        {
            ProductFamilyId = item.ProductFamilyId,
            SpecFamilyId = item.SpecFamilyId
        }, category);
        if (id <= 0) return null;

        var source = overrideId > 0 ? "料号例外" : familyLabel + "默认";

        var plan = InspectPlan.FindById(id);
        if (plan == null)
            throw new IqcBusinessException($"料号 {item.ItemCode} 的{label}指向不存在的方案 #{id}（来源：{source}）");
        if (plan.Status != PlanBindingService.StatusPublished || !plan.Enable)
            throw new IqcBusinessException($"料号 {item.ItemCode} 的{label}（{plan.PlanCode} v{plan.Version}，来源：{source}）未发布或已停用");
        if (!String.Equals(plan.Category, category, StringComparison.OrdinalIgnoreCase))
            throw new IqcBusinessException($"料号 {item.ItemCode} 的{label}（{plan.PlanCode} v{plan.Version}，来源：{source}）类别为 {plan.Category}，应为 {category}");

        return plan;
    }
}
