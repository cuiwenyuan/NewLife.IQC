using System;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 供应商主数据源（拉取模式适配层）。对应 <see cref="IReceiptSource"/> 的主数据版本。
/// </summary>
/// <remarks>
/// 实现约定：网络/协议层失败**直接抛出**（由服务层记失败并保留水位）；
/// 数据行问题（编码为空等）由 <see cref="MasterDataSyncService"/> 计入 Skipped，不影响同批其它行。
/// </remarks>
public interface ISupplierPullSource
{
    /// <summary>数据源名称（写入同步摘要）。</summary>
    String Name { get; }

    /// <summary>按时间水位翻页拉取供应商。</summary>
    /// <param name="since">时间水位（含）。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>一页供应商。</returns>
    Task<SupplierSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default);
}

/// <summary>物料主数据源（拉取模式适配层）。</summary>
public interface IItemMasterPullSource
{
    /// <summary>数据源名称（写入同步摘要）。</summary>
    String Name { get; }

    /// <summary>按时间水位翻页拉取物料。</summary>
    /// <param name="since">时间水位（含）。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>一页物料。</returns>
    Task<ItemMasterSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default);
}
