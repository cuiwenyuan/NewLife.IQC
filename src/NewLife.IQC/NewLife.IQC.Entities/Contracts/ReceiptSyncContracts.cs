using System;
using System.Collections.Generic;

namespace NewLife.IQC.Entities.Contracts;

/// <summary>收货单同步行（入向拉取契约，API-06）。</summary>
/// <remarks>
/// 与 <c>ReceiptSubmitDto</c>（API-00 推送）字段一致，但定位不同：
/// API-00 是 **上游推给本系统**，本契约供本系统 **主动向 ERP/OA 拉取**时承载返回数据。
/// 放在实体工程的理由同 <see cref="SupplierSyncItem"/>：Services 需要引用它，
/// 放 Web 层会导致 Services 反向依赖 Web。
/// </remarks>
public class ReceiptSyncItem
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

    /// <summary>外部单据标识（幂等键；为空时退化为按收货单号去重）。</summary>
    public String ExternalReceiptId { get; set; }

    /// <summary>来源标记；为空时由服务层置为 <c>Sync</c>。</summary>
    public String Source { get; set; }

    /// <summary>收货单行集合（一行对应一张检验单）。</summary>
    public IList<ReceiptSyncLine> Lines { get; set; } = new List<ReceiptSyncLine>();
}

/// <summary>收货单行同步行（入向拉取契约，API-06）。</summary>
public class ReceiptSyncLine
{
    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次（同 RC Line 复检递增）。</summary>
    public Int32 SequenceNo { get; set; }

    /// <summary>物料编码（必填，须已配置已发布检验方案）。</summary>
    public String ItemCode { get; set; }

    /// <summary>订单行数量。</summary>
    public Int32 OrderQty { get; set; }

    /// <summary>本行实收数量。</summary>
    public Int32 ReceivedQty { get; set; }
}

/// <summary>收货单分页返回（入向拉取契约，API-06）。</summary>
/// <remarks>
/// 同时容忍上游直接返回数组：<see cref="RestReceiptSource"/> 解析时若根节点是数组，
/// 会把元素装入 <see cref="Items"/> 且 <see cref="Total"/> 取元素个数。
/// </remarks>
public class ReceiptSyncPage
{
    /// <summary>符合条件的总条数（上游可分页时返回；0 表示未知）。</summary>
    public Int32 Total { get; set; }

    /// <summary>当前页收货单集合。</summary>
    public IList<ReceiptSyncItem> Items { get; set; } = new List<ReceiptSyncItem>();
}

/// <summary>检验结果回推行（出向推送契约，API-07）。</summary>
/// <remarks>
/// 字段与 <c>GET /api/integrations/results</c>（API-04）的返回结构保持一致，
/// 便于 ERP 侧用同一套模型处理「查」与「收」两条链路。
/// </remarks>
public class InspectionResultSyncItem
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
    public String ItemCode { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>单据状态：Review / Completed。</summary>
    public String Status { get; set; }

    /// <summary>处置结论：Accept / Reject / Concession / Pending / Voided。</summary>
    public String Disposition { get; set; }

    /// <summary>处置批准人。</summary>
    public String DispositionApprover { get; set; }

    /// <summary>处置日期。</summary>
    public DateTime? DispositionDate { get; set; }

    /// <summary>提交时间。</summary>
    public DateTime? SubmitTime { get; set; }

    /// <summary>创建时间。</summary>
    public DateTime CreateTime { get; set; }
}

/// <summary>结果回推批次（出向推送契约，API-07 请求体）。</summary>
public class ResultPushBatch
{
    /// <summary>本批检验结果行。</summary>
    public IList<InspectionResultSyncItem> Items { get; set; } = new List<InspectionResultSyncItem>();
}

/// <summary>同步明细失败项（拉取/回推共用）。</summary>
public class SyncFailure
{
    /// <summary>失败对象标识（收货单号 / 检验单号）。</summary>
    public String Key { get; set; }

    /// <summary>失败原因。</summary>
    public String Message { get; set; }
}
