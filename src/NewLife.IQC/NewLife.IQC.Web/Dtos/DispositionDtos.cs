using System;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 处置/审核请求体（FR-06/FR-07，独立审核动作，对应 Doc/09 决策 A）。
/// 与提交判定解耦：提交只产生系统判定结论，最终处置由本端点经人工审核落库并锁定。
/// </summary>
public class DispositionReviewDto
{
    /// <summary>最终处置结论：Accept（接收）/ Reject（拒收）/ Concession（让步接收）。</summary>
    public String Disposition { get; set; } = "Pending";

    /// <summary>批准人（让步接收必填；拒收建议填写）。</summary>
    public String Approver { get; set; }

    /// <summary>审核备注（可选）。</summary>
    public String Remark { get; set; }
}

/// <summary>处置结果（落库后回传）。</summary>
public class DispositionResultDto
{
    /// <summary>检验单编号。</summary>
    public Int32 OrderID { get; set; }

    /// <summary>检验单业务单号。</summary>
    public String OrderNo { get; set; } = "";

    /// <summary>最终处置结论。</summary>
    public String Disposition { get; set; } = "";

    /// <summary>批准人。</summary>
    public String Approver { get; set; }

    /// <summary>处置日期。</summary>
    public DateTime DispositionDate { get; set; }

    /// <summary>是否已锁定（锁定后不可再改）。</summary>
    public Boolean IsLocked { get; set; }
}

/// <summary>复检单生成结果（FR-03 / §4.3）。</summary>
public class RecheckResultDto
{
    /// <summary>复检单 ID。</summary>
    public Int32 OrderID { get; set; }

    /// <summary>复检单号。</summary>
    public String OrderNo { get; set; } = "";

    /// <summary>检验次数（原单 +1）。</summary>
    public Int32 InspectCount { get; set; }

    /// <summary>指向的原检验单号（复检链）。</summary>
    public String OriginalOrderNo { get; set; } = "";
}
