using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>就地补录的单条规格行（Doc/18 P2 录入页快速录入面板）。</summary>
public class DimensionSpecQuickRow
{
    /// <summary>检验项目编码（必填，须为该料号测量模板适用项）。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>标准值（必填，来自图纸）。</summary>
    public Decimal? StdValue { get; set; }

    /// <summary>上偏差（与 UpperLimit 二选一，二者都有时以偏差换算校验上下限）。</summary>
    public Decimal? UpperDeviation { get; set; }

    /// <summary>下偏差。</summary>
    public Decimal? LowerDeviation { get; set; }

    /// <summary>上限（与 UpperDeviation 二选一）。</summary>
    public Decimal? UpperLimit { get; set; }

    /// <summary>下限。</summary>
    public Decimal? LowerLimit { get; set; }

    /// <summary>单位（缺省 mm）。</summary>
    public String Unit { get; set; }

    /// <summary>小数位数（缺省 2）。</summary>
    public Int32? DecimalPlaces { get; set; }

    /// <summary>检具（空则回落字典默认）。</summary>
    public String Equipment { get; set; }

    /// <summary>参考值（性能参考说明，可空）。</summary>
    public String ReferenceValue { get; set; }
}

/// <summary>就地补录请求（一次补齐一个料号的全部缺规格测量项）。</summary>
public class DimensionSpecQuickRequest
{
    /// <summary>料号（必填）。</summary>
    public String ItemCode { get; set; }

    /// <summary>归入产品分类 Id（&gt;0 且料号当前未分类时写入，决定默认模板来源；0=不改）。</summary>
    public Int32 CategoryId { get; set; }

    /// <summary>审计原因（可空）：缺省记「检验录入页就地补录」，料号页维护抽屉传自己的原因，避免审计串味。</summary>
    public String Reason { get; set; }

    /// <summary>规格行集合。</summary>
    public IList<DimensionSpecQuickRow> Rows { get; set; } = [];
}

/// <summary>就地补录结果。</summary>
public class DimensionSpecQuickResult
{
    /// <summary>整批是否成功（任一行校验失败则整批不落库）。</summary>
    public Boolean Success => Errors.Count == 0;

    /// <summary>结果描述。</summary>
    public String Message { get; set; }

    /// <summary>新建行数。</summary>
    public Int32 Inserted { get; set; }

    /// <summary>更新行数。</summary>
    public Int32 Updated { get; set; }

    /// <summary>本次是否补上了产品分类（料号原 CategoryId=0 且请求指定 &gt;0）。</summary>
    public Boolean CategoryBound { get; set; }

    /// <summary>校验错误（非空表示整批未落库）。</summary>
    public List<String> Errors { get; set; } = [];
}

/// <summary>
/// 尺寸规格就地补录服务（Doc/18 P2）：质检员在检验录入页遇到缺规格测量项时，
/// 查图纸当场录入标准值/公差，落 <see cref="ItemDimensionSpec"/> 永久复用——
/// 「现场查图纸、当场录入、当天检验完」（2026-12-03 拍板），不阻塞建单。
/// </summary>
/// <remarks>
/// 与 Excel 导入（<see cref="DimensionSpecImportService"/>）的差异：入口是录入页而非后台页，
/// 权限为「录入检验结果」级；一次只补一个料号的少量行；顺带把料号归入产品分类（选一次永久记住）。
/// 同样采用全有或全无：任一行校验失败整批不落库，避免半补状态。
/// </remarks>
public class DimensionSpecQuickService
{
    /// <summary>单次补录行数上限（录入页一次补几项，远小于 Excel 导入上限）。</summary>
    public const Int32 MaxRows = 50;

    /// <summary>缺省审计原因（检验录入页就地补录）。</summary>
    public const String DefaultReason = "检验录入页就地补录";

    /// <summary>审计原因字段长度上限（与 ChangeLog.NewValue 500 留足余量，取值够区分入口即可）。</summary>
    public const Int32 MaxReasonLength = 50;

    /// <summary>执行就地补录。</summary>
    /// <param name="request">补录请求。</param>
    /// <returns>补录结果；<see cref="DimensionSpecQuickResult.Errors"/> 非空表示整批未落库。</returns>
/// <exception cref="IqcBusinessException">料号为空的请求、补录行缺检验项目或标准值、方案未解析到尺寸模板。</exception>
    public DimensionSpecQuickResult QuickAdd(DimensionSpecQuickRequest request)
    {
        var result = new DimensionSpecQuickResult();

        var itemCode = request?.ItemCode?.Trim();
        if (String.IsNullOrWhiteSpace(itemCode))
        {
            result.Errors.Add("料号不能为空");
            return result;
        }

        var rows = request.Rows?.Where(e => e != null).ToList() ?? [];
        if (rows.Count == 0)
        {
            result.Errors.Add("没有要补录的规格行");
            return result;
        }
        if (rows.Count > MaxRows)
        {
            result.Errors.Add($"补录行数 {rows.Count} 超过单次上限 {MaxRows}");
            return result;
        }

        var item = ItemMaster.FindByItemCode(itemCode)
            ?? Fail(result, $"料号 {itemCode} 不存在");

        // 逐行校验与公差换算（偏差 ↔ 上下限互推），全通过才落库
        var parsed = new List<(DimensionSpecQuickRow source, Decimal std, Decimal upperDev, Decimal lowerDev)>();
        var seen = new HashSet<String>(StringComparer.OrdinalIgnoreCase);
        foreach (var (row, idx) in rows.Select((r, i) => (r, i)))
        {
            var label = $"第 {idx + 1} 行（{row.InspectItemCode}）";
            if (String.IsNullOrWhiteSpace(row.InspectItemCode))
            {
                result.Errors.Add($"{label}：检验项目编码不能为空");
                continue;
            }
            if (!seen.Add(row.InspectItemCode.Trim()))
            {
                result.Errors.Add($"{label}：同一检验项目重复出现");
                continue;
            }
            if (row.StdValue == null)
            {
                result.Errors.Add($"{label}：标准值不能为空（查图纸录入）");
                continue;
            }

            // 偏差 ↔ 上下限互推：至少给出一侧；两侧都给时换算不一致按偏差为准校验提示
            if (row.UpperDeviation == null && row.UpperLimit == null)
            {
                result.Errors.Add($"{label}：缺少上偏差或上限（公差换算后都不能为空）");
                continue;
            }
            if (row.LowerDeviation == null && row.LowerLimit == null)
            {
                result.Errors.Add($"{label}：缺少下偏差或下限（公差换算后都不能为空）");
                continue;
            }

            var std = row.StdValue.Value;
            var upperDev = row.UpperDeviation ?? (row.UpperLimit.Value - std);
            var lowerDev = row.LowerDeviation ?? (row.LowerLimit.Value - std);
            parsed.Add((row, std, upperDev, lowerDev));
        }

        if (result.Errors.Count > 0 || item == null) return result;

        // 审计原因：缺省记「检验录入页就地补录」，料号页维护抽屉自带原因（否则审计里分不清入口）
        var reason = String.IsNullOrWhiteSpace(request.Reason) ? DefaultReason : request.Reason.Trim();
        if (reason.Length > MaxReasonLength) reason = reason[..MaxReasonLength];

        // 全有或全无：校验通过后开事务写库 + ChangeLog（与 Excel 导入同口径）
        var dal = ItemDimensionSpec.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            ChangeLogService changes = new();
            foreach (var (row, std, upperDev, lowerDev) in parsed)
            {
                var code = row.InspectItemCode.Trim();
                var entity = ItemDimensionSpec.FindByItemCodeAndInspectItemCode(itemCode, code);
                var dict = InspectItem.FindByInspectItemCode(code);

                if (entity == null)
                {
                    entity = new ItemDimensionSpec
                    {
                        ItemCode = itemCode,
                        InspectItemCode = code,
                        Enable = true
                    };
                    ApplyValues(entity, row, std, upperDev, lowerDev, dict);
                    entity.Insert();
                    changes.Write(ChangeLogService.ObjectItemDimensionSpec, Key(itemCode, code),
                        "*", "(无)", reason + "新增");
                    result.Inserted++;
                }
                else
                {
                    var before = ChangeLogService.Snapshot(entity, ChangeLogService.ObjectItemDimensionSpec);
                    ApplyValues(entity, row, std, upperDev, lowerDev, dict);
                    entity.Enable = true; // 补录视为修复：曾被停用的行一并恢复
                    entity.Update();
                    var changed = changes.Diff(ChangeLogService.ObjectItemDimensionSpec, Key(itemCode, code), before, entity);

                    // 覆盖已有值时另记一条整行事件：字段级日志只有旧值/新值，看不出这次改动来自哪个入口
                    if (changed > 0 && !String.IsNullOrWhiteSpace(request.Reason))
                        changes.Write(ChangeLogService.ObjectItemDimensionSpec, Key(itemCode, code),
                            "*", "(已配规格)", reason);
                    result.Updated++;
                }
            }

            // 补产品分类：只填空缺，不覆盖人工归属（Doc/13 v2.0「只填空缺不覆盖人工」）
            if (request.CategoryId > 0 && item.CategoryId == 0)
            {
                var category = ItemCategory.FindById(request.CategoryId);
                if (category == null || !category.Enable || category.Deleted > 0)
                    throw new IqcBusinessException($"产品分类 {request.CategoryId} 不存在或已停用，不能补录归属");
                item.CategoryId = category.Id;
                item.CategoryName = category.Name;
                item.Update();
                result.CategoryBound = true;
            }

            dal.Commit();
        }
        catch
        {
            dal.Rollback();
            throw;
        }

        // 规格表与方案解析走实体缓存，不清会表现为「补录成功但本次仍报缺规格」
        ItemDimensionSpec.Meta.Cache.Clear(null, true);
        ItemMaster.Meta.Cache.Clear(null, true);

        result.Message = $"补录完成：新建 {result.Inserted} 行，更新 {result.Updated} 行"
            + (result.CategoryBound ? "，已补上产品分类" : "");
        return result;
    }

    /// <summary>规格行的审计键，供 ChangeLog 定位（与 Excel 导入同口径）。</summary>
    public static String Key(String itemCode, String inspectItemCode) => itemCode + "|" + inspectItemCode;

    /// <summary>把请求行的业务字段应用到规格实体（含偏差/上下限换算与字典回落）。</summary>
    private static void ApplyValues(ItemDimensionSpec entity, DimensionSpecQuickRow row,
        Decimal std, Decimal upperDev, Decimal lowerDev, InspectItem dict)
    {
        entity.StdValue = std;
        entity.UpperDeviation = upperDev;
        entity.LowerDeviation = lowerDev;
        entity.UpperLimit = std + upperDev;
        entity.LowerLimit = std + lowerDev;
        entity.Unit = String.IsNullOrEmpty(row.Unit) ? entity.Unit : row.Unit;
        entity.DecimalPlaces = row.DecimalPlaces ?? (entity.Id > 0 ? entity.DecimalPlaces : 2);
        entity.IncludeUpper = entity.Id > 0 ? entity.IncludeUpper : true;
        entity.IncludeLower = entity.Id > 0 ? entity.IncludeLower : true;
        // 检具/参考值：行里给了用行的，否则保留原值（新行回落字典默认）
        if (!String.IsNullOrEmpty(row.Equipment)) entity.Equipment = row.Equipment;
        else if (entity.Id == 0 && !String.IsNullOrEmpty(dict?.Equipment)) entity.Equipment = dict.Equipment;
        if (!String.IsNullOrEmpty(row.ReferenceValue)) entity.ReferenceValue = row.ReferenceValue;
        else if (entity.Id == 0 && !String.IsNullOrEmpty(dict?.ReferenceValue)) entity.ReferenceValue = dict.ReferenceValue;
    }

    private static ItemMaster Fail(DimensionSpecQuickResult result, String message)
    {
        result.Errors.Add(message);
        return null;
    }
}
