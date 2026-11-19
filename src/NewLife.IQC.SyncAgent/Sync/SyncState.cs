using System;
using NewLife.Configuration;

namespace NewLife.IQC.SyncAgent.Sync;

/// <summary>同步水位。落盘于 <c>Config/SyncState.config</c>，每轮同步成功后更新。</summary>
/// <remarks>
/// 水位语义与 IQC 侧的拉取模式保持一致：<b>只记录"这一轮从哪个时间点开始取"，不记录"取到哪条记录"</b>。
/// 每轮起点 = 水位 - 重叠分钟数，靠上游的幂等键（<c>externalReceiptId</c> / <c>supplierCode</c> / <c>itemCode</c>）
/// 吸收重叠带来的重复。这样即使 ERP 侧有延迟提交（事务先写行、后提交抬头），也不会因为边界而漏单。
/// <para>★ 时间一律用<b>本机本地时间</b>，与 ERP 表里的 UpdateTime 同源；不要混用 UTC，否则会整体偏移 8 小时。</para>
/// </remarks>
public class SyncState : Config<SyncState>
{
    /// <summary>收货单水位（上一轮开始时间）</summary>
    public DateTime ReceiptLastTime { get; set; }

    /// <summary>供应商水位（上一轮开始时间）</summary>
    public DateTime SupplierLastTime { get; set; }

    /// <summary>料号水位（上一轮开始时间）</summary>
    public DateTime ItemMasterLastTime { get; set; }

    /// <summary>最近一次同步时间</summary>
    public DateTime LastRunTime { get; set; }

    /// <summary>最近一次同步结果摘要</summary>
    public String LastResult { get; set; } = "";
}
