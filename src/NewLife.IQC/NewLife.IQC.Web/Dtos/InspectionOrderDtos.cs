using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 检验单提交（含逐件实测值），对应 Doc/04 端点 <c>POST /api/inspection-order</c>。
/// 服务端接收后构造检验单/检验项/逐件记录，运行 <see cref="Services.InspectionJudger"/> 三级判定并落库。
/// </summary>
/// <remarks>
/// 检验项由前端动态配置（可来自方案默认项，也可自定义），故每项携带完整标准快照；
/// 数值/性能型逐件记录由 <c>MeasureValue</c> 判定，<c>PassFail</c> 仅作“已录入”标记（见 Doc/07 D-01）。
/// </remarks>
public class InspectionOrderSubmitDto
{
    /// <summary>物料编码。</summary>
    public String ItemCode { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>
    /// 收货单号，必填（关联收货单行）。
    /// 与 RCLineNo、InspectCount 组成唯一索引；空值会撞唯一键，提交/草稿端点均校验非空。
    /// </summary>
    public String RCNumber { get; set; }

    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>
    /// 生产批号（可选，最多 50 字符）。
    /// 从收货行带入，或在录入页手工填写；同一生产批可能对应多个 RC 行，追溯时按此字段聚合。
    /// </summary>
    public String ProductionBatchNo { get; set; }

    /// <summary>抽样模式：Category（分类）/ Unified（统一）。</summary>
    public String SampleMode { get; set; }

    /// <summary>外观抽检件数。</summary>
    public Int32 SampleCountVisual { get; set; }

    /// <summary>尺寸抽检件数。</summary>
    public Int32 SampleCountDimension { get; set; }

    /// <summary>性能抽检件数。</summary>
    public Int32 SampleCountFunction { get; set; }

    /// <summary>
    /// 续录中的原草稿 Id（仅 <c>POST /api/inspection-order/draft</c> 使用）。
    /// </summary>
    /// <remarks>
    /// 大于 0 表示「就地更新这张草稿」，为空/0 表示新建草稿。
    /// <c>GET /api/inspection-order/{id}</c> 回填草稿时会带回该值，前端续录后原样回传即可。
    /// <para>
    /// 之所以必须有这个字段：`InspectionOrder` 上有唯一索引
    /// `IU_InspectionOrder_RCNumber_RCLineNo_InspectCount`，同一 RC 行同一检验次序只允许一张单。
    /// 若续录存草稿时走「先建新单、再删旧草稿」，插入阶段就会撞索引报
    /// `Cannot insert duplicate key row`。就地更新可完全避开该冲突，也不会让单号跳号。
    /// </para>
    /// </remarks>
    public Int32? DraftId { get; set; }

    /// <summary>
    /// 继续检验的原单 Id（仅 <c>POST /api/inspection-order</c> 使用）。
    /// </summary>
    /// <remarks>
    /// 大于 0 表示「就地提交这张已存在的检验单」，适用于查询页「继续检验」入口：
    /// 收货单/复检服务预建的 <c>Pending</c> 单或修改中的 <c>InProgress</c> 单已有 RC 行占用，
    /// 若新建一张再提交会撞唯一索引 `IU_InspectionOrder_RCNumber_RCLineNo_InspectCount`，
    /// 也会把预建单孤留在库里。原单号、创建时间与检验次序（InspectCount）均保留。
    /// <c>GET /api/inspection-order/{id}</c> 对非草稿单回填该值，前端提交时原样回传。
    /// </remarks>
    public Int32? UpdateOrderId { get; set; }

    /// <summary>检验项集合（含逐件网格）。</summary>
    public List<OrderItemSubmitDto> Items { get; set; } = new List<OrderItemSubmitDto>();
}

/// <summary>
/// 检验项提交（含标准快照与逐件网格）。
/// </summary>
public class OrderItemSubmitDto
{
    /// <summary>项目编码（自定义项可为空）。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>项目名称。</summary>
    public String ItemName { get; set; }

    /// <summary>检验类别：Visual / Dimension / Function。</summary>
    public String Category { get; set; }

    /// <summary>来源：FromPlan / Custom。</summary>
    public String Source { get; set; }

    /// <summary>检具。</summary>
    public String Equipment { get; set; }

    /// <summary>标准值。</summary>
    public Decimal? StdValue { get; set; }

    /// <summary>上限（换算后）。</summary>
    public Decimal? UpperLimit { get; set; }

    /// <summary>下限（换算后）。</summary>
    public Decimal? LowerLimit { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>小数位数（判定前四舍五入）。</summary>
    public Int32 DecimalPlaces { get; set; }

    /// <summary>上限含边界。</summary>
    public Boolean IncludeUpper { get; set; }

    /// <summary>下限含边界。</summary>
    public Boolean IncludeLower { get; set; }

    /// <summary>允收不良数（Ac）。</summary>
    public Int32 Ac { get; set; }

    /// <summary>是否关键项。</summary>
    public Boolean IsKeyItem { get; set; }

    /// <summary>禁止让步接收。</summary>
    public Boolean ForbidConcession { get; set; }

    /// <summary>默认抽检数。</summary>
    public Int32 DefaultSampleCount { get; set; }

    /// <summary>参考值（性能测试用）。</summary>
    public String ReferenceValue { get; set; }

    /// <summary>
    /// 关键项依据（图纸号 / 规范条款 / 客诉单）。
    /// 从方案项带入并随单据快照落库：方案后续改版不影响已完成的判定依据追溯。
    /// </summary>
    public String Basis { get; set; }

    /// <summary>该项实际抽检件数。</summary>
    public Int32 SampleCount { get; set; }

    /// <summary>逐件实测值网格（PieceNo 从 1 递增）。</summary>
    public List<PieceValueDto> Pieces { get; set; } = new List<PieceValueDto>();
}

/// <summary>
/// 单件实测值提交。
/// </summary>
public class PieceValueDto
{
    /// <summary>第几件（1..N）。</summary>
    public Int32 PieceNo { get; set; }

    /// <summary>逐件值类型：目视 / 数值 / 性能。</summary>
    public String ValueType { get; set; }

    /// <summary>实测值（数值/性能型录入值；目视型可空）。</summary>
    public Decimal? MeasureValue { get; set; }

    /// <summary>
    /// 判定标记：目视型传 Pass/Fail/NA；数值/性能型留 None（未录）或 Pass（已录入标记）。
    /// 服务端以 <c>MeasureValue</c> 是否有值判定录入状态（见 Doc/07 D-01）。
    /// </summary>
    public String PassFail { get; set; }

    /// <summary>逐件级不适用（N/A）。</summary>
    public Boolean IsNa { get; set; }

    /// <summary>
    /// 该件不合格描述（按 检验项 + 第几件 落 DefectRecord）。仅录入页不合格处理区填写，
    /// 空值不落库；详情回填时原样带出，供草稿续录继续编辑。
    /// </summary>
    public String Description { get; set; }

    /// <summary>
    /// 该件缺陷类型编码（关联 <see cref="NewLife.IQC.Entities.DefectDict"/>，可空）。
    /// 与 <see cref="Description"/> 一起落 DefectRecord：编码用于归类统计（Pareto），
    /// 文字用于现场描述，两者都不强制——现场常常只能写文字。
    /// </summary>
    public String DefectCode { get; set; }
}

/// <summary>
/// 提交后返回的判定结果（L2 单项 + L3 整批）。
/// </summary>
public class OrderSubmitResultDto
{
    /// <summary>检验单 Id。</summary>
    public Int32 OrderId { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>整批结论：Accept / Reject。</summary>
    public String Disposition { get; set; }

    /// <summary>是否存在禁止让步项不合格（不可特采）。</summary>
    public Boolean ForbidConcession { get; set; }

    /// <summary>是否存在关键项不合格（一票否决）。</summary>
    public Boolean HasKeyItemFail { get; set; }

    /// <summary>各单项判定结果。</summary>
    public List<ItemResultDto> Items { get; set; } = new List<ItemResultDto>();
}

/// <summary>
/// 单项判定结果（返回用）。
/// </summary>
public class ItemResultDto
{
    /// <summary>项目编码。</summary>
    public String InspectItemCode { get; set; }

    /// <summary>项目名称。</summary>
    public String ItemName { get; set; }

    /// <summary>单项结论：Pass / Fail / NA / Pending。</summary>
    public String ItemResult { get; set; }
}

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
/// 草稿保存结果（POST /api/inspection-order/draft）。
/// </summary>
public class DraftResultDto
{
    /// <summary>检验单 Id。</summary>
    public Int32 OrderId { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>状态（应为 Draft）。</summary>
    public String Status { get; set; }
}
