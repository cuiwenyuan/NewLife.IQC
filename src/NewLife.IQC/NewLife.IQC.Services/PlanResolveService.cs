using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>料号在三张分类模板上的解析结果。</summary>
public class EffectivePlanSet
{
    /// <summary>外观模板；外观为硬必选，解析成功时必非空。</summary>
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

/// <summary>缺规格预检结果（Doc/18 P2，建单配置阶段的「规格待补」提示）。</summary>
public class MissingSpecResult
{
    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>料号当前产品分类 Id（0=未分类；就地补录面板据此展示所属分类）。</summary>
    public Int32 CategoryId { get; set; }

    /// <summary>缺规格的测量项清单（去重后）。</summary>
    public IList<MissingSpecItem> Missing { get; set; } = [];
}

/// <summary>缺规格的单个测量项。</summary>
public class MissingSpecItem
{
    /// <summary>检验项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>项目名称（取字典，缺字典回落编码）。</summary>
    public String ItemName { get; set; }

    /// <summary>字典默认检具（可空；就地补录面板预填）。</summary>
    public String Equipment { get; set; }
}

/// <summary>
/// 分类模板解析：料号例外指针 &gt; 产品分类默认指针 &gt; 0（该类不检），并把三份明细汇总成一份完整检验方案。
/// </summary>
/// <remarks>
/// 规则见 <c>Doc/13-产品分类与分类模板详细设计.md</c> §2、§3（两级回退：料号例外 &gt; 产品分类默认）。
/// 口径三条：外观硬必选；既有指针允许指向已冻结版本（换版不打断存量料号）；分类停用只阻止新指派，不阻断既有料号解析。
/// </remarks>
public class PlanResolveService
{
    /// <summary>按料号解析三张分类模板。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>三槽位解析结果（外观必非空）。</returns>
    /// <exception cref="IqcBusinessException">料号不存在、外观未配置、模板为草稿/停用/类别错配。</exception>
    /// <example>
    /// 建单前先解析模板：解析不到外观模板会直接报错，而不是等到判定阶段才发现没标准：
    /// <code>
    /// var set = new PlanResolveService().FindEffectivePlans("M-001");
    /// var items = new PlanResolveService().FindEffectiveItems("M-001");   // 尺寸/外观的实际检验项
    /// </code>
    /// </example>
    public EffectivePlanSet FindEffectivePlans(String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode)) throw new IqcBusinessException("料号不能为空");

        var item = ItemMaster.Finder.FindByCode(itemCode.Trim())
            ?? throw new IqcBusinessException($"料号 {itemCode} 不存在，无法解析检验方案模板");

        var categoryName = item.CategoryId > 0 ? item.CategoryName : String.Empty;
        if (String.IsNullOrEmpty(categoryName))
            categoryName = item.CategoryId > 0 ? item.Category?.Name ?? $"分类#{item.CategoryId}" : "未分类";

        var result = new EffectivePlanSet
        {
            Visual = Resolve(item, categoryName, InspectPlan.CategoryVisual, "外观模板", item.DefaultVisualPlanId),
            Dimension = Resolve(item, categoryName, InspectPlan.CategoryDimension, "尺寸模板", item.DefaultDimensionPlanId),
            Function = Resolve(item, categoryName, InspectPlan.CategoryFunction, "功能模板", item.DefaultFunctionPlanId)
        };

        // 外观为硬必选（业务约定 2026-12-08）：只靠表单层拦不住历史数据与 API 推送，解析层必须兜住
        if (result.Visual == null)
            throw new IqcBusinessException($"料号 {itemCode}（产品分类：{categoryName}）未解析到外观检验模板；外观为必检项，请先在产品分类或料号上绑定已发布的外观模板");

        return result;
    }

    /// <summary>按料号汇总三张分类模板的适用明细（外观 → 测量 → 功能）。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>汇总后的方案明细；测量项的标准值/公差来自料号尺寸规格表（Doc/14）。</returns>
    /// <exception cref="IqcBusinessException">同类别同项目码重复，或测量项缺少料号规格时中断（文案带就地补录指引）。</exception>
    public IList<InspectPlanLine> FindEffectiveItems(String itemCode)
    {
        var missing = new List<MissingSpecItem>();
        var result = CollectEffectiveItems(itemCode, missing);

        if (missing.Count > 0)
            throw new IqcBusinessException($"料号 {itemCode} 缺少 {missing.Count} 项尺寸规格：{String.Join("、", missing.Select(m => $"{m.InspectItemCode}（{m.ItemName}）"))}；请在检验录入页「尺寸」区就地补录后重试（补录一次永久复用），也可先在「尺寸规格」页批量导入（不按 0 判定）");

        return result;
    }

    /// <summary>按料号汇总适用明细（宽松模式，Doc/18 P2「缺规格不阻塞」）。</summary>
    /// <param name="itemCode">料号。</param>
    /// <param name="missing">缺规格测量项收集器（调用方传入，本方法逐项写入）。</param>
    /// <returns>汇总后的方案明细；缺规格的测量项**跳过不返回**，其余行为同 strict 版。</returns>
    /// <remarks>
    /// 与 strict 版的差异只在缺规格分支：不抛异常而是跳过并收集——
    /// 收货预建单（<see cref="ReceiptService"/>）与方案查询端点用宽松模式，
    /// 质检员就地补录后本次/下次检验即可用；提交时的兜底校验见 <c>InspectionOrderSubmitService</c>。
    /// </remarks>
/// <exception cref="IqcBusinessException">同一类别的检验项目在多张模板中重复（汇总冲突），调用方需先解冲突再建单。</exception>
    public IList<InspectPlanLine> FindEffectiveItemsLenient(String itemCode, ICollection<MissingSpecItem> missing)
        => CollectEffectiveItems(itemCode, missing);

    /// <summary>strict/lenient 共享的明细汇总实现。</summary>
    private IList<InspectPlanLine> CollectEffectiveItems(String itemCode, ICollection<MissingSpecItem> missing)
    {
        var plans = FindEffectivePlans(itemCode);
        var result = new List<InspectPlanLine>();
        var seen = new HashSet<String>(StringComparer.OrdinalIgnoreCase);

        // 测量项规格一次性查出，避免逐项 FindBy（走缓存但 3000 料号×11 项仍应批量）
        var specs = ItemDimensionSpec.Finder.FindAllByItemCode(itemCode).ToDictionary(
            e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);

        foreach (var plan in plans.Ordered())
        {
            foreach (var item in InspectPlanLine.FindAllApplicable(plan.Id))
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
                        var dict = InspectItem.FindByInspectItemCode(item.InspectItemCode);
                        missing.Add(new MissingSpecItem
                        {
                            InspectItemCode = item.InspectItemCode,
                            ItemName = dict?.ItemName ?? item.InspectItemCode,
                            Equipment = dict?.Equipment
                        });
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

        return result;
    }

    /// <summary>缺规格预检（Doc/18 P2）：建单配置阶段提示「哪些测量项缺规格」，不抛缺规格异常。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>缺规格清单与料号当前产品分类（供就地补录面板展示）。</returns>
    /// <remarks>
    /// 与 <see cref="FindEffectiveItems"/> 的差别：本方法只预检不落完整明细，
    /// 缺规格不抛异常（返回清单交前端展开就地补录面板）；模板不存在等配置错误仍抛异常。
    /// </remarks>
/// <exception cref="IqcBusinessException">料号为空或不存在、槽位指向的方案不存在/未发布/已停用/类别错配、尺寸规格缺失。</exception>
    public MissingSpecResult FindMissingSpecs(String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode)) throw new IqcBusinessException("料号不能为空");

        var item = ItemMaster.Finder.FindByCode(itemCode.Trim())
            ?? throw new IqcBusinessException($"料号 {itemCode} 不存在，无法解析检验方案模板");
        var plans = FindEffectivePlans(itemCode);

        var specs = ItemDimensionSpec.Finder.FindAllByItemCode(item.ItemCode).ToDictionary(
            e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);
        var result = new MissingSpecResult { ItemCode = item.ItemCode, CategoryId = item.CategoryId };
        var seen = new HashSet<String>(StringComparer.OrdinalIgnoreCase);

        foreach (var plan in plans.Ordered())
        {
            foreach (var line in InspectPlanLine.FindAllApplicable(plan.Id))
            {
                var category = String.IsNullOrEmpty(line.Category) ? plan.Category : line.Category;
                if (category != InspectPlan.CategoryDimension) continue;
                if (!seen.Add(line.InspectItemCode)) continue;
                if (specs.TryGetValue(line.InspectItemCode, out var spec) && spec.Enable != false) continue;

                var dict = InspectItem.FindByInspectItemCode(line.InspectItemCode);
                result.Missing.Add(new MissingSpecItem
                {
                    InspectItemCode = line.InspectItemCode,
                    ItemName = dict?.ItemName ?? line.InspectItemCode,
                    Equipment = dict?.Equipment
                });
            }
        }

        return result;
    }

    /// <summary>解析单个槽位：料号例外 &gt; 产品分类默认；可用性（发布/冻结、启用、类别）校验统一在此，报错带来源。</summary>
    /// <remarks>已冻结的历史版本仍可解析——发布新版只是不再允许「新绑定」，不应把既有料号一并打断。</remarks>
    private static InspectPlan Resolve(ItemMaster item, String categoryName, String category, String label, Int32 overrideId)
    {
        var id = InspectPlan.ResolvePlanId(item, category);
        if (id <= 0) return null;

        var source = overrideId > 0 ? "料号例外" : $"产品分类「{categoryName}」默认";

        var plan = InspectPlan.FindById(id);
        if (plan == null)
            throw new IqcBusinessException($"料号 {item.ItemCode} 的{label}指向不存在的方案 #{id}（来源：{source}）");
        if (!InspectPlan.IsReferable(plan.Status))
            throw new IqcBusinessException($"料号 {item.ItemCode} 的{label}（{plan.PlanCode} v{plan.Version}，来源：{source}）当前为 {plan.Status}，尚未发布，不能用于建单");
        if (!plan.Enable)
            throw new IqcBusinessException($"料号 {item.ItemCode} 的{label}（{plan.PlanCode} v{plan.Version}，来源：{source}）已停用，不能用于建单");
        if (!String.Equals(plan.Category, category, StringComparison.OrdinalIgnoreCase))
            throw new IqcBusinessException($"料号 {item.ItemCode} 的{label}（{plan.PlanCode} v{plan.Version}，来源：{source}）类别为 {plan.Category}，应为 {category}");

        return plan;
    }
}
