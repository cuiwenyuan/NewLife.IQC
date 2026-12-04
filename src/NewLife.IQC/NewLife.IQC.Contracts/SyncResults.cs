using System;
using System.Collections.Generic;

namespace NewLife.IQC.Contracts;

/// <summary>收货建单结果（API-00 / 内部 <c>POST /api/receipt</c> 的响应契约）。</summary>
/// <remarks>
/// 刻意只带单号、不带实体：响应体要能脱离 XCode 依赖被取数代理直接反序列化。
/// 服务端内部的建单结果（含 <c>Receipt</c> / <c>InspectionOrder</c> 实体）是另一回事，
/// 由 <c>ReceiptService</c> 自己的返回类型承载。
/// </remarks>
public class ReceiptGenResult
{
    /// <summary>是否幂等命中（该单此前已推送过）。</summary>
    public Boolean IsDuplicate { get; set; }

    /// <summary>本次生成的检验单号集合；幂等命中时为空。</summary>
    public IList<String> OrderNos { get; set; } = new List<String>();

    /// <summary>无方案降级警告（2026-12-04 用户定调）：料号暂无可用检验方案时已建空单（PlanId=0、无快照行），
    /// 提示 QE 在录入页手动添加检验项；非空不影响建单成功（200）。</summary>
    public IList<String> NoPlanWarnings { get; set; } = new List<String>();
}

/// <summary>主数据批量同步结果（API-02 / API-03 的响应契约）。</summary>
public class MasterDataSyncResult
{
    /// <summary>新增条数。</summary>
    public Int32 Inserted { get; set; }

    /// <summary>更新条数。</summary>
    public Int32 Updated { get; set; }

    /// <summary>跳过条数（缺自然键等无效行）。</summary>
    public Int32 Skipped { get; set; }

    /// <summary>逐条明细。</summary>
    public IList<SyncItemResult> Items { get; set; } = new List<SyncItemResult>();
}

/// <summary>主数据同步逐条明细。</summary>
public class SyncItemResult
{
    /// <summary>自然键（供应商编码 / 料号编码）。</summary>
    public String Code { get; set; }

    /// <summary>动作：Insert / Update / Skip。</summary>
    public String Action { get; set; }

    /// <summary>说明（跳过原因等）。</summary>
    public String Message { get; set; }
}
