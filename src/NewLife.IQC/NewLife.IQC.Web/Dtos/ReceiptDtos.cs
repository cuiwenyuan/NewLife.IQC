using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 收货单提交（API-00 入口，对应 Doc/04 端点 <c>POST /api/receipt</c>）。
/// </summary>
public class ReceiptSubmitDto
{
    /// <summary>收货单号（必填，唯一约束）。</summary>
    public String RCNumber { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>实收总数量。</summary>
    public Int32 ReceivedQty { get; set; }

    /// <summary>收货日期。</summary>
    public DateTime ReceiptDate { get; set; }

    /// <summary>外部单据标识（幂等键，重复推送命中已存在收货单）。</summary>
    public String ExternalReceiptId { get; set; }

    /// <summary>来源：Api / Manual。</summary>
    public String Source { get; set; }

    /// <summary>创建人（检验员或接口账号）。</summary>
    public String Creator { get; set; }

    /// <summary>收货单行集合（一行绑定一个 Sequence = 一检验单）。</summary>
    public List<ReceiptLineDto> Lines { get; set; } = new List<ReceiptLineDto>();
}

/// <summary>
/// 收货单行提交（对应 <see cref="ReceiptSubmitDto"/> 的 <see cref="ReceiptSubmitDto.Lines"/>）。
/// </summary>
public class ReceiptLineDto
{
    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次（同 RC Line 复检递增）。</summary>
    public Int32 SequenceNo { get; set; }

    /// <summary>物料编码。</summary>
    public String MaterialCode { get; set; }

    /// <summary>订单行数量。</summary>
    public Int32 OrderQty { get; set; }

    /// <summary>本行实收数量。</summary>
    public Int32 ReceivedQty { get; set; }
}

/// <summary>
/// 收货建单结果（对外暴露，去掉实体依赖）。
/// </summary>
public class ReceiptGenResultDto
{
    /// <summary>是否重复推送（幂等命中）。</summary>
    public Boolean IsDuplicate { get; set; }

    /// <summary>本次生成的检验单号集合（幂等命中时为空）。</summary>
    public List<String> OrderNos { get; set; } = new List<String>();
}
