using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

// 说明：检验单的**提交/草稿/结果** DTO（InspectionOrderSubmitDto / OrderItemSubmitDto / PieceValueDto /
// OrderSubmitResultDto / ItemResultDto / DraftResultDto）已移到服务层
// NewLife.IQC.Services.Dtos —— 它们是 InspectionOrderSubmitService 的入参/出参契约，
// 若留在 Web 层会让 Services 反向依赖 Web。JSON 形状与字段名未变，前端零影响。
// 本文件只保留「查询与列表」这类纯 Web 侧的 DTO。

/// <summary>
/// 检验单查询条件（GET /api/inspection-order）：四维筛选 + 分页。
/// </summary>
public class InspectionOrderQueryDto
{
    /// <summary>物料编码（模糊匹配）。</summary>
    public String ItemCode { get; set; }

    /// <summary>供应商编码（模糊匹配）。</summary>
    public String SupplierCode { get; set; }

    /// <summary>生产批号（模糊匹配，用于跨 RC 追溯同一生产批）。</summary>
    public String ProductionBatchNo { get; set; }

    /// <summary>创建时间起（含）。</summary>
    public DateTime? DateFrom { get; set; }

    /// <summary>创建时间止（含当日）。</summary>
    public DateTime? DateTo { get; set; }

    /// <summary>处置结论筛选：Accept / Reject / Concession / Pending（精确匹配）。</summary>
    public String Disposition { get; set; }

    /// <summary>
    /// 单据状态筛选：Pending / InProgress / Draft / Review / Completed / Voided（精确匹配）。
    /// </summary>
    /// <remarks>传 <c>Draft</c> 可列出全部「做到一半」的续录草稿，前端「继续录入」入口即靠此筛选。</remarks>
    public String Status { get; set; }

    /// <summary>页码（从 1 开始，默认 1）。</summary>
    public Int32 PageIndex { get; set; } = 1;

    /// <summary>每页条数（1..200，默认 20）。</summary>
    public Int32 PageSize { get; set; } = 20;
}

/// <summary>
/// 通用分页结果包装。
/// </summary>
/// <typeparam name="T">列表元素类型。</typeparam>
public class PagedResult<T>
{
    /// <summary>总记录数。</summary>
    public Int32 Total { get; set; }

    /// <summary>当前页码。</summary>
    public Int32 PageIndex { get; set; }

    /// <summary>每页条数。</summary>
    public Int32 PageSize { get; set; }

    /// <summary>总页数。</summary>
    public Int32 TotalPages { get; set; }

    /// <summary>本页数据。</summary>
    public List<T> Items { get; set; } = new List<T>();
}

/// <summary>
/// 检验单列表项（查询返回）。
/// </summary>
public class InspectionOrderListItemDto
{
    /// <summary>检验单 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>物料编码。</summary>
    public String ItemCode { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>生产批号（同批到货拆分多个 RC 行时用于聚合追溯）。</summary>
    public String ProductionBatchNo { get; set; }

    /// <summary>状态：Pending/InProgress/Draft/Review/Completed/Voided。</summary>
    public String Status { get; set; }

    /// <summary>处置结论：Accept / Reject / Concession / Pending。</summary>
    public String Disposition { get; set; }

    /// <summary>是否锁定。</summary>
    public Boolean IsLocked { get; set; }

    /// <summary>检验次数（1=初检，2 起为复检）。列表需要它区分复检单，否则用户看不出哪行是重检。</summary>
    public Int32 InspectCount { get; set; }

    /// <summary>原检验单号（复检单指向原单，初检为 null）。</summary>
    public String OriginalOrderNo { get; set; }

    /// <summary>创建人（服务端按登录用户留痕，不接受客户端指定）。</summary>
    public String CreateUserName { get; set; }

    /// <summary>创建时间。</summary>
    public DateTime CreateTime { get; set; }

    /// <summary>最后更新人。</summary>
    public String UpdateUserName { get; set; }

    /// <summary>最后更新时间。</summary>
    public DateTime UpdateTime { get; set; }

    /// <summary>提交时间（草稿为 null）。</summary>
    public DateTime? SubmitTime { get; set; }
}

/// <summary>
/// 录入页运行选项（GET /api/inspection-order/entry-options）。
/// </summary>
/// <remarks>
/// 把后台上可维护的开关一次性带给前端，避免前端硬编码策略。
/// 服务端是唯一事实源：前端只按返回的布尔值切换行为，开关改了刷新页面即生效。
/// </remarks>
public class EntryOptionsDto
{
    /// <summary>
    /// 尺寸实测值是否默认填标准值（2026-12-11，仅作用于尺寸/测量类）。
    /// </summary>
    /// <remarks>
    /// <c>true</c> = 录入页按该项标准值预填，只改有差异的件；
    /// <c>false</c> = 留空由检验员逐件手填（与本次改造前行为一致）。
    /// </remarks>
    public Boolean PrefillMeasureValue { get; set; }
}
