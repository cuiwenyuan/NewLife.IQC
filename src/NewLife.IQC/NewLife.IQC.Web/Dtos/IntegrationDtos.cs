using System;

namespace NewLife.IQC.Web.Dtos;

/// <summary>对外检验结果查询条件（FR-09 API-04）。所有条件为精确匹配，空值不过滤。</summary>
public class ExternalResultQueryDto
{
    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>收货单号（RC Number）。</summary>
    public String RCNumber { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>创建时间起（含）。</summary>
    public DateTime? DateFrom { get; set; }

    /// <summary>创建时间止（含当日）。</summary>
    public DateTime? DateTo { get; set; }

    /// <summary>页码，从 1 开始。</summary>
    public Int32 PageIndex { get; set; } = 1;

    /// <summary>每页条数。</summary>
    public Int32 PageSize { get; set; } = 20;
}

/// <summary>对外检验结果（只读，整批结论层级，不含逐件实测与内部判定细节）。</summary>
public class ExternalInspectionResultDto
{
    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>收货单号。</summary>
    public String RCNumber { get; set; }

    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次。</summary>
    public Int32 SequenceNo { get; set; }

    /// <summary>检验次数（1=初检，2+=复检）。</summary>
    public Int32 InspectCount { get; set; }

    /// <summary>物料编码。</summary>
    public String MaterialCode { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>单据状态：Pending/InProgress/Draft/Review/Completed/Voided。</summary>
    public String Status { get; set; }

    /// <summary>处置结论：Accept / Reject / Concession / Pending / Voided。</summary>
    public String Disposition { get; set; }

    /// <summary>处置批准人（拒收/特采时）。</summary>
    public String DispositionApprover { get; set; }

    /// <summary>处置日期。</summary>
    public DateTime? DispositionDate { get; set; }

    /// <summary>提交时间。</summary>
    public DateTime? SubmitTime { get; set; }

    /// <summary>创建时间。</summary>
    public DateTime CreateTime { get; set; }
}
