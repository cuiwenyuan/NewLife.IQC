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

/// <summary>尺寸模板适用的单个测量项（Doc/14 §7.1 料号页维护清单口径）。</summary>
/// <remarks>仅模板侧信息：标准值/公差来自料号规格表（<see cref="ItemDimensionSpec"/>），不在模板里。</remarks>
public class DimensionTemplateItem
{
    /// <summary>检验项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>项目名称（取字典，缺字典回落方案明细/编码）。</summary>
    public String ItemName { get; set; }

    /// <summary>检具（字典优先，回落方案明细；可空）。</summary>
    public String Equipment { get; set; }

    /// <summary>参考值（字典优先，回落方案明细；可空）。</summary>
    public String ReferenceValue { get; set; }
}

/// <summary>料号尺寸模板解析结果（全量适用项，含尚未配规格的项）。</summary>
/// <remarks>
/// 与 <see cref="MissingSpecResult"/> 同源但语义相反：这里给「模板要求什么」，
/// 后者给「还缺什么」；维护抽屉两者都要，故由同一份收集实现产出。
/// </remarks>
public class DimensionTemplateSet
{
    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称。</summary>
    public String ItemName { get; set; }

    /// <summary>料号当前产品分类 Id（0=未分类）。</summary>
    public Int32 CategoryId { get; set; }

    /// <summary>实际生效的测量模板（形如 PLAN-DIM v2）；空表示未配置。</summary>
    public String DimensionPlanTitle { get; set; }

    /// <summary>是否完全没有尺寸模板（料号例外槽位与分类默认都为空，或该分类不检尺寸）。</summary>
    public Boolean NoTemplate { get; set; }

    /// <summary>模板适用测量项（去重、按方案明细顺序）。</summary>
    public IList<DimensionTemplateItem> Items { get; set; } = [];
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

        return BuildEffectivePlans(item);
    }

    /// <summary>按已加载的料号主数据解析三张分类模板（收货建单一次预载多行料号时复用，避免逐行再查 ItemMaster）。</summary>
    /// <param name="item">料号主数据。</param>
    /// <returns>三槽位解析结果（外观必非空）。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> 为 null。</exception>
    /// <exception cref="IqcBusinessException">外观未配置、模板为草稿/停用/类别错配。</exception>
    public EffectivePlanSet FindEffectivePlans(ItemMaster item)
    {
        if (item == null) throw new ArgumentNullException(nameof(item));

        return BuildEffectivePlans(item);
    }

    /// <summary>按料号主数据解析三槽位模板（string 与 ItemMaster 两个入口共用）。</summary>
    private static EffectivePlanSet BuildEffectivePlans(ItemMaster item)
    {
        var itemCode = item.ItemCode;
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

    /// <summary>
    /// 按已解析的三槽位方案汇总适用明细（宽松模式），避免调用方先 <see cref="FindEffectivePlans(String)"/> 再重复解析一次。
    /// </summary>
    /// <param name="itemCode">料号（用于取料号尺寸规格）。</param>
    /// <param name="plans">已解析的方案集合（与 <paramref name="itemCode"/> 同料号）。</param>
    /// <param name="missing">缺规格测量项收集器（调用方传入，本方法逐项写入）。</param>
    /// <returns>汇总后的方案明细；缺规格的测量项跳过不返回。</returns>
    /// <exception cref="IqcBusinessException">同一类别的检验项目在多张模板中重复（汇总冲突），调用方需先解冲突再建单。</exception>
    public IList<InspectPlanLine> FindEffectiveItemsLenient(String itemCode, EffectivePlanSet plans, ICollection<MissingSpecItem> missing)
    {
        if (plans == null) throw new ArgumentNullException(nameof(plans));
        return CollectEffectiveItems(itemCode, plans, missing);
    }

    /// <summary>strict/lenient 共享的明细汇总实现。</summary>
    private IList<InspectPlanLine> CollectEffectiveItems(String itemCode, ICollection<MissingSpecItem> missing)
        => CollectEffectiveItems(itemCode, FindEffectivePlans(itemCode), missing);

    /// <summary>按已解析方案汇总明细：收货建单/方案查询已有方案集合时复用，避免同一料号每行解析两次。</summary>
    private IList<InspectPlanLine> CollectEffectiveItems(String itemCode, EffectivePlanSet plans, ICollection<MissingSpecItem> missing)
    {
        var result = new List<InspectPlanLine>();
        var seen = new HashSet<String>(StringComparer.OrdinalIgnoreCase);

        // 测量项规格一次性查出，避免逐项 FindBy（走缓存但 3000 料号×11 项仍应批量）
        var specs = ItemDimensionSpec.Finder.FindAllByItemCode(itemCode).ToDictionary(
            e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);

        foreach (var plan in plans.Ordered())
        {
            // 恒查库取独立实体：下面会把模板行的标准值覆盖为料号规格，若用生成方法 FindAllApplicable
            // （表行数 < MaxCacheCount 时返回缓存实体引用），改写会污染缓存，把 A 料号规格串给 B 料号。
            foreach (var item in InspectPlanLine.Finder.FindApplicableByPlanId(plan.Id))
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
    /// 判定口径 = 模板全量适用项 − 已配且启用（Doc/14 §7.1，与维护清单同源）。
    /// <para>只解析尺寸槽位，<b>不要求外观模板就绪</b>：本方法服务的是「补料号尺寸规格」，
    /// 走 <see cref="FindEffectivePlans(String)"/> 会因外观未配抛异常，把基础资料维护卡在建单前置条件上。
    /// 尺寸模板项直接取自 <see cref="FindDimensionTemplateItems"/>，与维护清单共用同一解析源。</para>
    /// </remarks>
    /// <exception cref="IqcBusinessException">料号为空或不存在、尺寸槽位指向的方案不存在/未发布/已停用/类别错配。</exception>
    public MissingSpecResult FindMissingSpecs(String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode)) throw new IqcBusinessException("料号不能为空");

        // 只解析尺寸槽位（与 FindDimensionTemplateItems 同源），不再走要求外观必配的 FindEffectivePlans。
        var dimension = FindDimensionTemplateItems(itemCode);

        var specs = ItemDimensionSpec.Finder.FindAllByItemCode(dimension.ItemCode).ToDictionary(
            e => e.InspectItemCode, StringComparer.OrdinalIgnoreCase);
        var result = new MissingSpecResult { ItemCode = dimension.ItemCode, CategoryId = dimension.CategoryId };

        foreach (var template in dimension.Items)
        {
            if (specs.TryGetValue(template.InspectItemCode, out var spec) && spec.Enable != false) continue;

            result.Missing.Add(new MissingSpecItem
            {
                InspectItemCode = template.InspectItemCode,
                ItemName = template.ItemName,
                Equipment = template.Equipment
            });
        }

        return result;
    }

    /// <summary>按料号解析尺寸模板的全量适用项（Doc/14 §7.1 料号页「尺寸规格」抽屉）。</summary>
    /// <param name="itemCode">料号。</param>
    /// <returns>模板适用项与生效模板标题；未配尺寸模板时 <see cref="DimensionTemplateSet.NoTemplate"/> 为 true、明细为空。</returns>
    /// <remarks>
    /// <para>只解析尺寸槽位，<b>不要求外观模板就绪</b>：本方法服务的是「维护料号尺寸规格」，
    /// 与建单无关；若走 <see cref="FindEffectivePlans(String)"/> 会因外观未配而报错，把一个基础资料维护动作卡在建单前置条件上。</para>
    /// <para>收集口径与 <see cref="FindMissingSpecs"/> 共用 <see cref="CollectDimensionItems"/>，
    /// 保证「维护清单里显示的行」和「缺规格预检说缺的行」不会各说各话。</para>
    /// </remarks>
    /// <exception cref="IqcBusinessException">料号为空或不存在、尺寸槽位指向的方案不存在/未发布/已停用/类别错配。</exception>
    public DimensionTemplateSet FindDimensionTemplateItems(String itemCode)
    {
        if (String.IsNullOrWhiteSpace(itemCode)) throw new IqcBusinessException("料号不能为空");

        var item = ItemMaster.Finder.FindByCode(itemCode.Trim())
            ?? throw new IqcBusinessException($"料号 {itemCode} 不存在，无法解析尺寸规格模板");

        var categoryName = item.CategoryId > 0 ? item.CategoryName : String.Empty;
        if (String.IsNullOrEmpty(categoryName))
            categoryName = item.CategoryId > 0 ? item.Category?.Name ?? $"分类#{item.CategoryId}" : "未分类";

        var plan = Resolve(item, categoryName, InspectPlan.CategoryDimension, "尺寸模板", item.DefaultDimensionPlanId);

        var result = new DimensionTemplateSet
        {
            ItemCode = item.ItemCode,
            ItemName = item.ItemName,
            CategoryId = item.CategoryId,
            DimensionPlanTitle = plan == null ? null : $"{plan.PlanCode} v{plan.Version}",
            NoTemplate = plan == null
        };
        if (plan == null) return result;

        foreach (var template in CollectDimensionItems([plan]))
            result.Items.Add(template);

        return result;
    }

    /// <summary>strict/lenient/维护清单共享的「模板侧尺寸测量项」收集实现。</summary>
    /// <param name="plans">已解析的方案集合（按外观 → 测量 → 功能顺序调用）。</param>
    /// <returns>去重后的模板适用测量项；项目名称/检具/参考值取字典，缺字典回落方案明细。</returns>
    /// <remarks>只收 <see cref="InspectPlan.CategoryDimension"/> 明细——测量项才配料号规格，外观/功能项没有标准值。</remarks>
    private static IEnumerable<DimensionTemplateItem> CollectDimensionItems(IEnumerable<InspectPlan> plans)
    {
        var seen = new HashSet<String>(StringComparer.OrdinalIgnoreCase);

        foreach (var plan in plans)
        {
            foreach (var line in InspectPlanLine.FindAllApplicable(plan.Id))
            {
                var category = String.IsNullOrEmpty(line.Category) ? plan.Category : line.Category;
                if (category != InspectPlan.CategoryDimension) continue;
                if (!seen.Add(line.InspectItemCode)) continue;

                var dict = InspectItem.FindByInspectItemCode(line.InspectItemCode);
                yield return new DimensionTemplateItem
                {
                    InspectItemCode = line.InspectItemCode,
                    ItemName = dict?.ItemName ?? line.InspectItemCode,
                    Equipment = dict?.Equipment ?? line.Equipment,
                    ReferenceValue = dict?.ReferenceValue ?? line.ReferenceValue
                };
            }
        }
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
