using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Entities.Audit;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>
/// 变更日志（FR-11）：对关键对象的字段做「改前 / 改后」留痕，只增不删。
/// </summary>
/// <remarks>
/// <para><b>为什么不用实体 Hook 自动记</b>：XCode 的 <c>OnUpdate</c> 只能拿到新值，旧值在更新时已经丢了；
/// 且在 Hook 里做 diff 会把逐件检验值（InspectRecord，一次提交几十上百行）也一并刷进日志，
/// 日志量会远超业务数据。因此这里是 <b>显式埋点</b>：调用方在动作前 <see cref="Snapshot"/>、动作后 <see cref="Diff"/>，
/// 只对真正需要审计的几个动作留痕（提交、审核、方案发布、料号绑定、联系人维护）。</para>
/// <para><b>只记业务字段</b>：8 个审计列（Create/Update*）与 <c>SortCode</c>/<c>Deleted</c>/<c>Enabled</c> 不在留痕清单里，
/// 它们的变化由审计列自身表达，重复记一遍只会淹没真正要看的内容。</para>
/// <para><b>值格式化</b>：null → 空串、<c>DateTime</c> → <c>yyyy-MM-dd HH:mm:ss</c>、布尔 → <c>true</c>/<c>false</c>，
/// 超 500 字符截断（列长度），避免长文本把插入打回。</para>
/// </remarks>
public class ChangeLogService
{
    #region 对象类型与留痕字段
    /// <summary>检验单。</summary>
    public const String ObjectInspectionOrder = "InspectionOrder";

    /// <summary>检验方案（版本行）。</summary>
    public const String ObjectInspectPlan = "InspectPlan";

    /// <summary>物料主数据（料号）。</summary>
    public const String ObjectItemMaster = "ItemMaster";

    /// <summary>产品族（外观/功能模板默认绑定）。</summary>
    public const String ObjectProductFamily = "ProductFamily";

    /// <summary>规格族（测量模板默认绑定）。</summary>
    public const String ObjectSpecFamily = "SpecFamily";

    /// <summary>料号尺寸规格（Excel 长表导入）。</summary>
    public const String ObjectItemDimensionSpec = "ItemDimensionSpec";

    /// <summary>供应商联系人。</summary>
    public const String ObjectSupplierContact = "SupplierContact";

    /// <summary>单值字段长度上限（与 <c>ChangeLog.OldValue/NewValue</c> 列宽一致）。</summary>
    public const Int32 MaxValueLength = 500;

    /// <summary>各对象类型的留痕字段（改动这些字段才写日志）。</summary>
    private static readonly Dictionary<String, String[]> _watched = new(StringComparer.OrdinalIgnoreCase)
    {
        [ObjectInspectionOrder] =
        [
            "Status", "Disposition", "DispositionApprover", "DispositionDate",
            "IsLocked", "ItemCode", "SupplierCode", "RCNumber", "RCLineNo", "InspectCount",
            "PlanId", "PlanVersion", "VisualPlanId", "FunctionPlanId", "DimensionPlanId", "SubmitTime",
            // 让步边界四列（C-5）：谁批的、批了哪批货、要不要隔离、要不要供应商整改，都要留痕
            "ConcessionScope", "IsolationRequired", "ExtraVerification", "SupplierActionRequired"
        ],
        [ObjectInspectPlan] = ["PlanCode", "Category", "Version", "Status", "Enable", "Publisher"],
        [ObjectItemMaster] =
        [
            "ItemCode", "ItemName", "ProductFamilyId", "SpecFamilyId",
            "DefaultVisualPlanId", "DefaultFunctionPlanId", "DefaultDimensionPlanId",
            "DefaultSupplierCode", "Enable"
        ],
        [ObjectProductFamily] = ["FamilyCode", "FamilyName", "DefaultVisualPlanId", "DefaultFunctionPlanId", "Enable"],
        [ObjectSpecFamily] = ["FamilyCode", "FamilyName", "ProductFamilyId", "DefaultDimensionPlanId", "Enable"],
        [ObjectItemDimensionSpec] =
        [
            "ItemCode", "InspectItemCode", "StdValue", "UpperDeviation", "LowerDeviation",
            "UpperLimit", "LowerLimit", "Unit", "DecimalPlaces", "IncludeUpper", "IncludeLower",
            "Equipment", "ReferenceValue", "Enable"
        ],
        [ObjectSupplierContact] = ["ContactName", "Email", "Phone", "IsPrimary", "Enable"]
    };

    /// <summary>取某对象的留痕字段清单。</summary>
    /// <param name="objectType">对象类型。</param>
    /// <returns>字段名数组；未知类型返回空数组（此时不会记录任何变更）。</returns>
    public static String[] FieldsOf(String objectType)
        => objectType != null && _watched.TryGetValue(objectType, out var fields) ? fields : [];

    /// <summary>对象类型 → 实体类型（测试用它校验留痕字段拼写，避免字段名写错后静默记空值）。</summary>
    /// <param name="objectType">对象类型。</param>
    /// <returns>实体类型；未知类型返回 <c>null</c>。</returns>
    public static Type TypeOf(String objectType) => objectType?.ToLowerInvariant() switch
    {
        "inspectionorder" => typeof(InspectionOrder),
        "inspectplan" => typeof(InspectPlan),
        "itemmaster" => typeof(ItemMaster),
        "productfamily" => typeof(ProductFamily),
        "specfamily" => typeof(SpecFamily),
        "itemdimensionspec" => typeof(ItemDimensionSpec),
        "suppliercontact" => typeof(SupplierContact),
        _ => null
    };

    /// <summary>取全部对象类型（供页面下拉）。</summary>
    /// <returns>对象类型清单。</returns>
    public static String[] ObjectTypes() => _watched.Keys.ToArray();
    #endregion

    #region 埋点
    /// <summary>
    /// 取「改前」快照：动作之前调用，动作之后把同一个实体丢给 <see cref="Diff"/>。
    /// </summary>
    /// <param name="entity">被改动的实体（改之前）。</param>
    /// <param name="objectType">对象类型。</param>
    /// <returns>字段名 → 文本值。</returns>
    public static IDictionary<String, String> Snapshot(IEntity entity, String objectType)
    {
        var snapshot = new Dictionary<String, String>(StringComparer.OrdinalIgnoreCase);
        if (entity == null) return snapshot;

        foreach (var field in FieldsOf(objectType))
            snapshot[field] = Format(entity[field]);

        return snapshot;
    }

    /// <summary>
    /// 比较快照与当前实体，把变化的字段逐条写成日志。
    /// </summary>
    /// <param name="objectType">对象类型。</param>
    /// <param name="objectId">对象主键（字符串形式）。</param>
    /// <param name="before">动作前的快照；为空表示新建（此时不记录，创建事实由审计列表达）。</param>
    /// <param name="after">动作后的实体。</param>
    /// <returns>写入的日志行数。</returns>
    public Int32 Diff(String objectType, String objectId, IDictionary<String, String> before, IEntity after)
    {
        if (before == null || before.Count == 0 || after == null) return 0;

        var count = 0;
        foreach (var field in FieldsOf(objectType))
        {
            if (!before.TryGetValue(field, out var oldText)) continue;

            var newText = Format(after[field]);
            if (String.Equals(oldText, newText, StringComparison.Ordinal)) continue;

            Write(objectType, objectId, field, oldText, newText);
            count++;
        }

        return count;
    }

    /// <summary>记一条整对象级事件（如删除），<c>FieldName</c> 记为 <c>*</c>。</summary>
    /// <param name="objectType">对象类型。</param>
    /// <param name="objectId">对象主键。</param>
    /// <param name="oldSummary">删除/作废前的摘要（例如「张工 / zhang@x.cn / 主联系人」）。</param>
    /// <param name="newSummary">变更后状态描述，默认「(已删除)」。</param>
    /// <returns>写入行数（固定 1）。</returns>
    public Int32 WriteDelete(String objectType, String objectId, String oldSummary, String newSummary = "(已删除)")
        => Write(objectType, objectId, "*", oldSummary, newSummary);

    /// <summary>写一条字段级日志。</summary>
    /// <param name="objectType">对象类型。</param>
    /// <param name="objectId">对象主键。</param>
    /// <param name="field">字段名（<c>*</c> 表示整对象事件）。</param>
    /// <param name="oldValue">旧值。</param>
    /// <param name="newValue">新值。</param>
    /// <returns>写入行数（固定 1）。</returns>
    public Int32 Write(String objectType, String objectId, String field, String oldValue, String newValue)
    {
        var user = AuditContext.Current;

        var log = new ChangeLog
        {
            ObjectType = Trim(objectType, 50),
            ObjectId = Trim(objectId, 50),
            FieldName = Trim(field, 50),
            OldValue = Trim(oldValue, MaxValueLength),
            NewValue = Trim(newValue, MaxValueLength),
            Operator = Trim(user.UserName, 50),
            OperateTime = DateTime.Now,
            Ip = Trim(user.IP, 50),
            Enable = true,
            Deleted = 0,
            Enabled = 1
        };
        log.Insert();

        return 1;
    }
    #endregion

    #region 查询
    /// <summary>分页查询变更日志（按编号倒序）。</summary>
    /// <param name="objectType">对象类型（精确，可空）。</param>
    /// <param name="objectId">对象 Id（精确，可空）。</param>
    /// <param name="fieldName">字段名（精确，可空）。</param>
    /// <param name="operatorName">操作人（模糊，可空）。</param>
    /// <param name="start">操作时间起（含）。</param>
    /// <param name="end">操作时间止（不含）。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">页大小（调用方钳制上限）。</param>
    /// <param name="total">符合条件的总行数。</param>
    /// <returns>当前页日志。</returns>
    public IList<ChangeLog> SearchPaged(String objectType, String objectId, String fieldName, String operatorName,
        DateTime start, DateTime end, Int32 pageIndex, Int32 pageSize, out Int32 total)
    {
        var exp = new WhereExpression();

        if (!objectType.IsNullOrEmpty()) exp &= ChangeLog.Col.ObjectType == objectType;
        if (!objectId.IsNullOrEmpty()) exp &= ChangeLog.Col.ObjectId == objectId;
        if (!fieldName.IsNullOrEmpty()) exp &= ChangeLog.Col.FieldName == fieldName;
        if (!operatorName.IsNullOrEmpty()) exp &= ChangeLog.Col.Operator.Contains(operatorName.Trim());
        exp &= ChangeLog.Col.OperateTime >= start & ChangeLog.Col.OperateTime < end;

        // 数据库侧分页（LIMIT/OFFSET，不用 PageParameter —— 它在临时 SQLite 下 TotalCount 恒 0）
        total = (Int32)ChangeLog.FindCount(exp, null, null, 0, 0);
        if (total == 0) return [];

        var skip = (pageIndex - 1) * pageSize;
        if (skip >= total) return [];

        return ChangeLog.FindAll(exp, "Id Desc", null, skip, pageSize) ?? [];
    }

    /// <summary>取某对象的变更历史（按时间倒序），用于详情页追溯。</summary>
    /// <param name="objectType">对象类型。</param>
    /// <param name="objectId">对象主键。</param>
    /// <param name="take">最多取多少条。</param>
    /// <returns>变更记录。</returns>
    public IList<ChangeLog> GetHistory(String objectType, String objectId, Int32 take = 50)
    {
        if (objectType.IsNullOrEmpty() || objectId.IsNullOrEmpty()) return [];

        var exp = ChangeLog.Col.ObjectType == objectType & ChangeLog.Col.ObjectId == objectId;

        return ChangeLog.FindAll(exp, "Id Desc", null, 0, take <= 0 ? 50 : take) ?? [];
    }
    #endregion

    #region 辅助
    /// <summary>实体字段值转可读文本（null → 空串，时间统一到秒）。</summary>
    /// <param name="value">字段值。</param>
    /// <returns>文本值。</returns>
    public static String Format(Object value) => value switch
    {
        null => String.Empty,
        String s => s,
        DateTime dt => dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        Boolean b => b ? "true" : "false",
        Single or Double or Decimal => Convert.ToString(value, CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };

    /// <summary>截断到指定长度（列宽保护）。</summary>
    private static String Trim(String value, Int32 max)
    {
        if (value == null) return String.Empty;
        return value.Length <= max ? value : value.Substring(0, max);
    }
    #endregion
}
