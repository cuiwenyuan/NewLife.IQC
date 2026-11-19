using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NewLife.IQC.Entities.Contracts;

namespace NewLife.IQC.Services.Integration;

/// <summary>
/// 检验结果回推出口（出向适配层）。把「推给谁」与「推什么」解耦：
/// 本期实现 <see cref="RestResultSink"/>，将来换 MQ / 中间库 / 文件投递只需新增实现。
/// </summary>
/// <remarks>
/// 实现约定：失败**直接抛出**（服务层据此不推进水位，下次重推整批），
/// 成功即认为整批已送达，故上游应保证批次内幂等（按检验单号覆盖写）。
/// </remarks>
public interface IResultSink
{
    /// <summary>出口名称（写入回推摘要）。</summary>
    String Name { get; }

    /// <summary>推送一批检验结果。</summary>
    /// <param name="items">结果行集合（非空）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>异步任务。</returns>
    Task PushAsync(IList<InspectionResultSyncItem> items, CancellationToken cancellationToken = default);
}
