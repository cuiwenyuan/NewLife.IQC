using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.SyncAgent.Contracts;

namespace NewLife.IQC.SyncAgent.Erp;

/// <summary>ERP/OA 侧取数源。</summary>
/// <remarks>
/// 抽成接口是为了：① 现在只有 SQL Server 一种实现，将来接 Oracle/WebService 不改调用方；
/// ② 编排层可以脱离数据库做单元测试。
/// <para>★ 取数一律按 <c>since</c> 增量，实现类不得做全表扫描——ERP 生产库经不起。</para>
/// </remarks>
public interface IErpSource
{
    /// <summary>读取供应商增量。</summary>
    /// <param name="since">起始时间（含）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>供应商集合；无数据返回空集合。</returns>
    Task<IList<SupplierSyncItem>> ReadSuppliersAsync(DateTime since, CancellationToken cancellationToken = default);

    /// <summary>读取料号增量。</summary>
    /// <param name="since">起始时间（含）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>料号集合；无数据返回空集合。</returns>
    Task<IList<ItemMasterSyncItem>> ReadItemMastersAsync(DateTime since, CancellationToken cancellationToken = default);

    /// <summary>读取收货单增量（抬头 + 行已聚合）。</summary>
    /// <param name="since">起始时间（含）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>收货单集合；无数据返回空集合。</returns>
    Task<IList<ReceiptSyncItem>> ReadReceiptsAsync(DateTime since, CancellationToken cancellationToken = default);
}
