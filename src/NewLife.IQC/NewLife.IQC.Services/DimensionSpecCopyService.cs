using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>目标已有规格时的处理策略。</summary>
public enum DimensionSpecConflictStrategy
{
    /// <summary>覆盖：用源规格改写目标已有行。</summary>
    Overwrite,

    /// <summary>跳过：目标已有行保持原值，只补不存在的行。</summary>
    Skip,

    /// <summary>报错：任一目标已有选中项目则整批不落库。</summary>
    Error
}

/// <summary>一次「从料号复制」的结果。</summary>
public class DimensionSpecCopyResult
{
    /// <summary>是否成功落库。</summary>
    public Boolean Success { get; set; }

    /// <summary>可直接展示的结果描述。</summary>
    public String Message { get; set; }

    /// <summary>源料号。</summary>
    public String SourceItemCode { get; set; }

    /// <summary>源料号规格总数。</summary>
    public Int32 SourceSpecCount { get; set; }

    /// <summary>本次复制的项目数（源规格行 × 目标料号数）。</summary>
    public Int32 SelectedCount { get; set; }

    /// <summary>目标料号数。</summary>
    public Int32 TargetCount { get; set; }

    /// <summary>新建规格行数。</summary>
    public Int32 Inserted { get; set; }

    /// <summary>覆盖更新规格行数。</summary>
    public Int32 Updated { get; set; }

    /// <summary>因策略跳过的规格行数。</summary>
    public Int32 Skipped { get; set; }

    /// <summary>连带设置测量模板槽位的目标料号数。</summary>
    public Int32 PlanBound { get; set; }

    /// <summary>拒绝原因（非空表示整批未落库）。</summary>
    public IList<String> Errors { get; set; } = [];

    /// <summary>每个目标料号的处理明细。</summary>
    public IList<DimensionSpecCopyTargetResult> Targets { get; set; } = [];
}

/// <summary>单个目标料号的复制明细。</summary>
public class DimensionSpecCopyTargetResult
{
    /// <summary>目标料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>新建行数。</summary>
    public Int32 Inserted { get; set; }

    /// <summary>更新行数。</summary>
    public Int32 Updated { get; set; }

    /// <summary>跳过行数。</summary>
    public Int32 Skipped { get; set; }

    /// <summary>是否连带设置了测量模板槽位。</summary>
    public Boolean PlanBound { get; set; }

    /// <summary>测量模板说明（含是否沿用源料号模板）。</summary>
    public String PlanNote { get; set; }
}

/// <summary>
/// 料号尺寸规格「从源料号复制到多个目标料号」（Doc/14）：Cube 后台批量维护入口。
/// </summary>
/// <remarks>
/// <para><b>四要素</b>：源料号（提供规格）、目标料号（批量粘贴，支持逗号/分号/换行/空格分隔）、
/// 选中项目（可勾选，空表示全部）、冲突策略（覆盖 / 跳过 / 报错）。</para>
/// <para><b>测量模板连带</b>：源料号「实际生效」的测量模板 Id（料号例外 &gt; 产品分类默认）写到目标料号的
/// <c>DefaultDimensionPlanId</c> 例外槽位——不是复制源的原始槽位值。否则源走分类默认时槽位为 0，
/// 目标会跟着落到自己的分类默认，得到不同模板。源本身没有测量模板（0）时不写，目标保持原样。</para>
/// <para><b>整批语义</b>：校验失败或 <see cref="DimensionSpecConflictStrategy.Error"/> 命中冲突时整批不落库；
/// 覆盖 / 跳过策略下逐目标处理，全部在一个事务内完成。</para>
/// </remarks>
public class DimensionSpecCopyService
{
    /// <summary>单次复制的最大目标料号数，防止误粘贴拖垮请求。</summary>
    public const Int32 MaxTargets = 500;

    /// <summary>
    /// 执行复制。
    /// </summary>
    /// <param name="sourceItemCode">源料号。</param>
    /// <param name="targetText">目标料号文本（多种分隔符均可）。</param>
    /// <param name="selectedInspectItemCodes">勾选的项目编码；null 或空表示全部。</param>
    /// <param name="strategy">目标已有规格时的策略。</param>
    /// <param name="copyDimensionPlan">是否连带复制测量模板槽位。</param>
    /// <returns>复制结果；<see cref="DimensionSpecCopyResult.Errors"/> 非空表示整批未落库。</returns>
    public DimensionSpecCopyResult Copy(String sourceItemCode, String targetText,
        IList<String> selectedInspectItemCodes, DimensionSpecConflictStrategy strategy, Boolean copyDimensionPlan)
    {
        DimensionSpecCopyResult result = new()
        {
            SourceItemCode = sourceItemCode,
            Message = "复制完成",
            Success = false
        };

        #region 校验
        if (String.IsNullOrWhiteSpace(sourceItemCode))
        {
            result.Errors.Add("源料号不能为空");
            return Fail(result);
        }

        var items = ItemMaster.FindAll().ToDictionary(e => e.ItemCode, StringComparer.OrdinalIgnoreCase);
        var source = items.TryGetValue(sourceItemCode.Trim(), out var s) ? s : null;
        if (source == null)
        {
            result.Errors.Add($"源料号 {sourceItemCode} 不存在");
            return Fail(result);
        }

        var targets = ParseTargets(targetText);
        if (targets.Count == 0)
        {
            result.Errors.Add("没有可复制的目标料号（请用逗号、分号、空格或换行分隔）");
            return Fail(result);
        }
        if (targets.Count > MaxTargets)
        {
            result.Errors.Add($"目标料号 {targets.Count} 个，超过单次上限 {MaxTargets}，请分批复制");
            return Fail(result);
        }

        var sourceSpecs = ItemDimensionSpec.Finder.FindAllByItemCode(source.ItemCode)
            .Where(e => e.Enable != false).ToList();
        result.SourceSpecCount = sourceSpecs.Count;
        if (sourceSpecs.Count == 0)
        {
            result.Errors.Add($"源料号 {source.ItemCode} 没有可复制的规格行");
            return Fail(result);
        }

        // 勾选项目：空=全部；非空时逐个确认源里确有该行，拼错编码及时报错
        var wanted = selectedInspectItemCodes?.Where(e => !String.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
        IEnumerable<ItemDimensionSpec> chosen;
        if (wanted.Count == 0)
        {
            chosen = sourceSpecs;
        }
        else
        {
            var unknown = wanted.Where(c => !sourceSpecs.Any(e => e.InspectItemCode.EqualIgnoreCase(c))).ToList();
            if (unknown.Count > 0)
            {
                result.Errors.Add($"源料号 {source.ItemCode} 没有这些项目：{String.Join("、", unknown)}");
                return Fail(result);
            }
            chosen = sourceSpecs.Where(e => wanted.Any(c => c.EqualIgnoreCase(e.InspectItemCode))).ToList();
        }

        var picked = chosen.ToList();
        result.SelectedCount = picked.Count;

        // 目标料号存在性 + 是否与源相同
        IList<ItemMaster> targetItems = new List<ItemMaster>();
        foreach (var code in targets)
        {
            if (code.EqualIgnoreCase(source.ItemCode))
            {
                result.Errors.Add($"目标料号 {code} 与源料号相同，无需复制");
                continue;
            }
            if (!items.TryGetValue(code, out var target))
            {
                result.Errors.Add($"目标料号 {code} 不存在");
                continue;
            }
            targetItems.Add(target);
        }
        if (result.Errors.Count > 0) return Fail(result);

        // 源实际生效的测量模板（料号例外 > 产品分类默认）
        var sourcePlanId = InspectPlan.ResolvePlanId(source, InspectPlan.CategoryDimension);
        var sourcePlan = sourcePlanId > 0 ? InspectPlan.FindById(sourcePlanId) : null;
        #endregion

        #region 冲突预检（Error 策略整批回滚）
        var existing = ItemDimensionSpec.FindAll().ToDictionary(
            e => DimensionSpecImportService.Key(e.ItemCode, e.InspectItemCode), StringComparer.OrdinalIgnoreCase);

        if (strategy == DimensionSpecConflictStrategy.Error)
        {
            IList<String> conflicts = new List<String>();
            foreach (var target in targetItems)
            {
                foreach (var row in picked)
                {
                    if (existing.ContainsKey(DimensionSpecImportService.Key(target.ItemCode, row.InspectItemCode)))
                        conflicts.Add($"{target.ItemCode} / {row.InspectItemCode}");
                }
            }
            if (conflicts.Count > 0)
            {
                result.Errors.Add($"已有规格冲突 {conflicts.Count} 处（{String.Join("、", conflicts.Take(10))}"
                    + (conflicts.Count > 10 ? "…" : "") + "），已整批取消，请改用「覆盖」或「跳过」策略");
                return Fail(result);
            }
        }
        #endregion

        #region 落库
        var dal = ItemDimensionSpec.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            ChangeLogService changes = new();
            foreach (var target in targetItems)
            {
                DimensionSpecCopyTargetResult detail = new() { ItemCode = target.ItemCode };

                foreach (var row in picked)
                {
                    var key = DimensionSpecImportService.Key(target.ItemCode, row.InspectItemCode);
                    existing.TryGetValue(key, out var entity);
                    if (entity != null && strategy == DimensionSpecConflictStrategy.Skip)
                    {
                        detail.Skipped++;
                        result.Skipped++;
                        continue;
                    }

                    if (entity == null)
                    {
                        entity = new ItemDimensionSpec();
                        DimensionSpecImportService.CopyValues(entity, row, target.ItemCode);
                        entity.Insert();
                        changes.Write(ChangeLogService.ObjectItemDimensionSpec, key, "*", "(无)",
                            $"从源料号 {source.ItemCode} 复制（第 {row.InspectItemCode} 项）");
                        detail.Inserted++;
                        result.Inserted++;
                    }
                    else
                    {
                        var before = ChangeLogService.Snapshot(entity, ChangeLogService.ObjectItemDimensionSpec);
                        DimensionSpecImportService.CopyValues(entity, row, target.ItemCode);
                        entity.Update();
                        changes.Diff(ChangeLogService.ObjectItemDimensionSpec, key, before, entity);
                        detail.Updated++;
                        result.Updated++;
                    }
                }

                // 连带测量模板：把源「实际生效」的模板写到目标例外槽位
                if (copyDimensionPlan && sourcePlanId > 0)
                {
                    if (target.DefaultDimensionPlanId != sourcePlanId)
                    {
                        var before = ChangeLogService.Snapshot(target, ChangeLogService.ObjectItemMaster);
                        target.DefaultDimensionPlanId = sourcePlanId;
                        target.Update();
                        changes.Diff(ChangeLogService.ObjectItemMaster, target.ItemCode, before, target);
                    }
                    detail.PlanBound = true;
                    detail.PlanNote = $"{sourcePlan?.PlanCode ?? ""} v{sourcePlan?.Version ?? 0}（源自 {source.ItemCode} 实际生效模板）";
                    result.PlanBound++;
                }
                else if (copyDimensionPlan)
                {
                    detail.PlanNote = "源料号未配置测量模板，目标槽位保持不变";
                }

                result.Targets.Add(detail);
            }
            dal.Commit();
        }
        catch
        {
            dal.Rollback();
            throw;
        }
        #endregion

        // 规格表 + 料号模板指针都走实体缓存，不清会出现「复制成功但建单仍按旧模板/旧规格」
        ItemDimensionSpec.Meta.Cache.Clear(null, true);
        ItemMaster.Meta.Cache.Clear(null, true);
        result.TargetCount = targetItems.Count;
        result.Success = true;
        result.Message = $"复制完成：{result.TargetCount} 个目标料号，新建 {result.Inserted} 行、覆盖 {result.Updated} 行、跳过 {result.Skipped} 行"
            + (result.PlanBound > 0 ? $"，连带设置测量模板 {result.PlanBound} 个" : "");
        return result;
    }

    /// <summary>失败结果的统一收口。</summary>
    private static DimensionSpecCopyResult Fail(DimensionSpecCopyResult result)
    {
        result.Success = false;
        result.Message = $"复制失败：{String.Join("；", result.Errors)}";
        return result;
    }

    /// <summary>解析批量粘贴的目标料号：逗号 / 中文逗号 / 分号 / 中文分号 / 换行 / 空格 / Tab。</summary>
    public static IList<String> ParseTargets(String text)
    {
        if (String.IsNullOrWhiteSpace(text)) return [];
        return text.Split([',', '，', ';', '；', '\r', '\n', '\t', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Trim()).Where(e => !String.IsNullOrEmpty(e))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
