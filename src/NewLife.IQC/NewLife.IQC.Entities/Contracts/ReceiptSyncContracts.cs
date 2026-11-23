using System;
using System.Collections.Generic;

namespace NewLife.IQC.Entities.Contracts;

/// <summary>收货单同步行（API-00 外部推送 / API-07 拉取共用契约）。</summary>
/// <remarks>
/// 与 <c>ReceiptSubmitDto</c> 字段一致，但那个是 Web 层 DTO（内部 <c>POST /api/receipt</c> 用）。
/// 本契约同时承载两个方向：外部系统推给本系统（<c>POST /api/integrations/receipts</c>），
/// 以及本系统主动向 ERP/OA 拉取时的返回数据（API-07）。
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

/// <summary>收货单行同步行（拉取模式契约，API-07）。</summary>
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

    /// <summary>
    /// 生产批号（供应商生产批次，可选）。
    /// 用于跨多个 RC 行追溯同一生产批；不传时照常建单，只是这些单没有批号可追。
    /// </summary>
    public String ProductionBatchNo { get; set; }

    /// <summary>订单行数量。</summary>
    public Int32 OrderQty { get; set; }

    /// <summary>本行实收数量。</summary>
    public Int32 ReceivedQty { get; set; }
}

/// <summary>收货单分页返回（拉取模式契约，API-07）。</summary>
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

/// <summary>同步明细失败项。</summary>
public class SyncFailure
{
    /// <summary>失败对象标识（收货单号）。</summary>
    public String Key { get; set; }

    /// <summary>失败原因。</summary>
    public String Message { get; set; }
}
