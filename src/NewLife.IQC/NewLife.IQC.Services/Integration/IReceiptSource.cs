using System;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 收货单数据源（拉取模式适配层）。把「从哪里取收货单」与「取来怎么落库」解耦：
/// 本期实现 <see cref="RestReceiptSource"/>（REST/JSON），
/// 将来换成中间库直读、消息队列或文件投递只需新增一个实现，<see cref="ReceiptSyncService"/> 不动。
/// </summary>
/// <remarks>
/// 实现约定：网络/协议层失败**直接抛出**（由服务层记失败并保留水位，下次重试）；
/// 业务数据问题（缺方案等）由服务层逐单捕获，不影响同批其它单据。
/// </remarks>
public interface IReceiptSource
{
    /// <summary>数据源名称（写入同步摘要，便于排障时区分渠道）。</summary>
    String Name { get; }

    /// <summary>按时间水位翻页拉取收货单。</summary>
    /// <param name="since">时间水位（含），上游应返回收货日期或更新时间不早于该时刻的单据。</param>
    /// <param name="pageIndex">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>一页收货单。</returns>
    Task<ReceiptSyncPage> PullAsync(DateTime since, Int32 pageIndex, Int32 pageSize, CancellationToken cancellationToken = default);
}
