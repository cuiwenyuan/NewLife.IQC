using System;

namespace NewLife.IQC.Services.Dtos;

// 说明：处置/复检的入参出参 DTO 由服务层拥有（DispositionService / RecheckService 直接收发它们）。
// 留在 NewLife.IQC.Web/Dtos 会让 Services 反向依赖 Web。JSON 形状与字段名未变，前端零影响。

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

    /// <summary>
    /// 让步范围（订单号 / 数量）。让步接收必填。
    /// 这四列是「让步接收之后怎么管」的书面约定，没有范围的让步等于没有边界的特采。
    /// </summary>
    public String ConcessionScope { get; set; }

    /// <summary>让步件是否需要隔离标识（避免与合格品混放误发）。</summary>
    public Boolean IsolationRequired { get; set; }

    /// <summary>让步额外验证要求（如全检外观 / 加做功能测试）。</summary>
    public String ExtraVerification { get; set; }

    /// <summary>是否要求供应商提交整改（后续可挂 8D / CAPA）。</summary>
    public Boolean SupplierActionRequired { get; set; }
}

/// <summary>处置结果（落库后回传）。</summary>
public class DispositionResultDto
{
    /// <summary>检验单编号。</summary>
    public Int32 OrderId { get; set; }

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

    /// <summary>让步范围（非让步时为 null）。</summary>
    public String ConcessionScope { get; set; }

    /// <summary>让步件是否需隔离标识。</summary>
    public Boolean IsolationRequired { get; set; }

    /// <summary>让步额外验证要求。</summary>
    public String ExtraVerification { get; set; }

    /// <summary>是否要求供应商整改。</summary>
    public Boolean SupplierActionRequired { get; set; }
}

/// <summary>复检单生成结果（FR-03 / §4.3）。</summary>
public class RecheckResultDto
{
    /// <summary>复检单 Id。</summary>
    public Int32 OrderId { get; set; }

    /// <summary>复检单号。</summary>
    public String OrderNo { get; set; } = "";

    /// <summary>检验次数（原单 +1）。</summary>
    public Int32 InspectCount { get; set; }

    /// <summary>指向的原检验单号（复检链）。</summary>
    public String OriginalOrderNo { get; set; } = "";
}
