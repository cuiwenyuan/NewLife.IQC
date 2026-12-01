using System;
using System.Collections.Generic;

namespace NewLife.IQC.Contracts;

/// <summary>收货单同步行（API-00 外部推送 / API-07 拉取共用契约）。</summary>
/// <remarks>
/// 同时承载两个方向：外部系统推给本系统（<c>POST /api/integrations/receipts</c>），
/// 以及本系统主动向 ERP/OA 拉取时的返回数据（API-07）。
/// <para>
/// ★ 本类型原本在服务端（<c>NewLife.IQC.Entities.Contracts</c>）与取数代理（<c>NewLife.IQC.SyncAgent.Contracts</c>）
/// 各定义一份，靠 <c>SyncAgentContractTests</c> 的报文快照兜底防漂移。现收敛到本工程，
/// 两侧引用同一类型，字段漂移从「测试能发现」变成「根本编不过」。
/// </para>
/// </remarks>
public class ReceiptSyncItem
{
    /// <summary>收货单号（必填，IQC 侧唯一约束）。</summary>
    public String RCNumber { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>实收总数量（抬头汇总值，由各行 <see cref="ReceiptSyncLine.ReceivedQty"/> 求和得到）。</summary>
    public Int32 ReceivedQty { get; set; }

    /// <summary>收货日期。</summary>
    public DateTime ReceiptDate { get; set; }

    /// <summary>
    /// 外部单据标识（幂等键）。为空时服务端退化为按收货单号去重。
    /// ★ 建议必填：不传则重复推送会撞唯一索引返回 500。
    /// </summary>
    public String ExternalReceiptId { get; set; }

    /// <summary>来源标记。取数代理显式传 <c>Sync</c>；为空时服务端置为 <c>Sync</c>（内部接口默认 <c>Api</c>）。</summary>
    public String Source { get; set; }

    /// <summary>收货单行集合（一行对应 IQC 侧一张检验单）。</summary>
    public IList<ReceiptSyncLine> Lines { get; set; } = new List<ReceiptSyncLine>();
}

/// <summary>收货单行同步行（API-00 推送 / API-07 拉取共用契约）。</summary>
public class ReceiptSyncLine
{
    /// <summary>收货单行号（同单内唯一）。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号（行级；为空时服务端回落到抬头 PO 号）。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次（同 RC 行复检递增，首次为 1）。</summary>
    /// <remarks>默认 1：报文省略该字段时按首次到货处理，避免落库成 0 触发唯一索引冲突。</remarks>
    public Int32 SequenceNo { get; set; } = 1;

    /// <summary>料号（必填，IQC 侧须已配置已发布的生效检验方案）。</summary>
    public String ItemCode { get; set; }

    /// <summary>
    /// 生产批号（供应商生产批次，可选）。
    /// 取数 SQL 里带上同名别名（ProductionBatchNo）就会自动上送；不带则跳过，不影响建单。
    /// </summary>
    public String ProductionBatchNo { get; set; }

    /// <summary>订单行数量。</summary>
    public Int32 OrderQty { get; set; }

    /// <summary>本行实收数量。</summary>
    public Int32 ReceivedQty { get; set; }
}

/// <summary>收货单分页返回（拉取模式契约，API-07）。</summary>
/// <remarks>
/// 同时容忍上游直接返回数组：<c>RestReceiptSource</c> 解析时若根节点是数组，
/// 会把元素装入 <see cref="Items"/> 且 <see cref="Total"/> 取元素个数。
/// </remarks>
public class ReceiptSyncPage
{
    /// <summary>符合条件的总条数（上游可分页时返回；0 表示未知）。</summary>
    public Int32 Total { get; set; }

    /// <summary>当前页收货单集合。</summary>
    public IList<ReceiptSyncItem> Items { get; set; } = new List<ReceiptSyncItem>();
}

/// <summary>收货单取消请求（API-05 输入契约）。</summary>
/// <remarks>
/// 仅保留收货单号：<c>Receipt</c> 无备注字段，取消原因暂不落库，由接口日志（<c>ApiLog</c>）留存调用上下文。
/// </remarks>
public class ReceiptCancelRequest
{
    /// <summary>收货单号（必填）。</summary>
    public String RCNumber { get; set; }
}

/// <summary>同步明细失败项。</summary>
public class SyncFailure
{
    /// <summary>失败对象标识（收货单号）。</summary>
    public String Key { get; set; }

    /// <summary>失败原因。</summary>
    public String Message { get; set; }
}
