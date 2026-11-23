using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 整改记录（出参，对应 <c>Rectification</c> 实体去掉库内列）。
/// </summary>
public class RectificationDto
{
    /// <summary>整改记录 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>检验单 Id。</summary>
    public Int32 OrderId { get; set; }

    /// <summary>检验单号（快照）。</summary>
    public String OrderNo { get; set; }

    /// <summary>收货单号（快照）。</summary>
    public String RCNumber { get; set; }

    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>供应商编码（快照）。</summary>
    public String SupplierCode { get; set; }

    /// <summary>料号（快照）。</summary>
    public String ItemCode { get; set; }

    /// <summary>原因分析。</summary>
    public String Cause { get; set; }

    /// <summary>临时措施。</summary>
    public String InterimAction { get; set; }

    /// <summary>长期措施。</summary>
    public String LongTermAction { get; set; }

    /// <summary>责任人。</summary>
    public String Owner { get; set; }

    /// <summary>要求完成日期。</summary>
    public DateTime? DueDate { get; set; }

    /// <summary>状态：Open / Closed。</summary>
    public String Status { get; set; }

    /// <summary>验证批号。</summary>
    public String VerifyBatchNo { get; set; }

    /// <summary>验证结论：Pending / Pass / Fail。</summary>
    public String VerifyResult { get; set; }

    /// <summary>验证日期。</summary>
    public DateTime? VerifyDate { get; set; }

    /// <summary>验证说明。</summary>
    public String VerifyRemark { get; set; }

    /// <summary>登记人。</summary>
    public String CreateUserName { get; set; }

    /// <summary>登记时间。</summary>
    public DateTime CreateTime { get; set; }

    /// <summary>最后更新人。</summary>
    public String UpdateUserName { get; set; }

    /// <summary>最后更新时间。</summary>
    public DateTime UpdateTime { get; set; }
}

/// <summary>
/// 整改登记请求（POST /api/rectification）。
/// </summary>
public class RectificationSaveDto
{
    /// <summary>记录 Id；0 或不传表示新增。</summary>
    public Int32 Id { get; set; }

    /// <summary>检验单 Id（必填）。</summary>
    public Int32 OrderId { get; set; }

    /// <summary>原因分析（必填，≤500）。</summary>
    public String Cause { get; set; }

    /// <summary>临时措施（≤500）。</summary>
    public String InterimAction { get; set; }

    /// <summary>长期措施（≤500）。</summary>
    public String LongTermAction { get; set; }

    /// <summary>责任人（≤50）。</summary>
    public String Owner { get; set; }

    /// <summary>要求完成日期。</summary>
    public DateTime? DueDate { get; set; }
}

/// <summary>
/// 整改验证请求（POST /api/rectification/{id}/verify）——「下批验证」这一步。
/// </summary>
public class RectificationVerifyDto
{
    /// <summary>验证批号（必填，≤50）：哪一批货验证的整改效果。</summary>
    public String VerifyBatchNo { get; set; }

    /// <summary>结论：Pass（闭环）/ Fail（继续跟踪）。</summary>
    public String Result { get; set; }

    /// <summary>验证说明（≤500）。</summary>
    public String Remark { get; set; }
}

/// <summary>
/// 某张单的整改列表（GET /api/rectification）。
/// </summary>
/// <remarks>顺带回检验单的最小信息，前端抽屉标题不用再查一次单。</remarks>
public class RectificationListDto
{
    /// <summary>检验单 Id。</summary>
    public Int32 OrderId { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>收货单号（仅 <c>pending</c> 端点回填，便于前端确认查的是哪一行）。</summary>
    public String RCNumber { get; set; }

    /// <summary>收货单行号（仅 <c>pending</c> 端点回填）。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>整批结论（决定能否新增整改：只有 Reject / Concession 可新增）。</summary>
    public String Disposition { get; set; }

    /// <summary>是否为已闭环的单据（已锁定，整改仍可登记，仅提示）。</summary>
    public Boolean IsLocked { get; set; }

    /// <summary>整改记录。</summary>
    public List<RectificationDto> Items { get; set; } = [];
}
