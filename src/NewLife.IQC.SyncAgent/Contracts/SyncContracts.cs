using System;
using System.Collections.Generic;

namespace NewLife.IQC.SyncAgent.Contracts;

/// <summary>
/// 收货单同步契约（对齐 IQC 侧 <c>ReceiverSyncItem</c>，接口 API-00，推送路径 <c>POST /api/integrations/receipts</c>）。
/// </summary>
/// <remarks>
/// 本项目的 DTO 是<b>独立定义</b>的，不引用 IQC 的实体工程——Agent 部署在 ERP 服务器上，
/// 拖进 XCode + SQL Server 全套依赖得不偿失。代价是字段要与服务端手工对齐，
/// 由 <c>SyncAgentContractTests</c> 的契约快照兜底：服务端字段一改，那边测试立刻红。
/// </remarks>
public class ReceiptSyncItem
{
    /// <summary>收货单号（必填，IQC 侧唯一约束）。</summary>
    public String RCNumber { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>实收总数量（抬头汇总值，由各行 ReceivedQty 求和得到）。</summary>
    public Int32 ReceivedQty { get; set; }

    /// <summary>收货日期。</summary>
    public DateTime ReceiptDate { get; set; }

    /// <summary>外部单据标识（幂等键）。★ 建议必填：不传则重复推送会撞唯一索引返回 500。</summary>
    public String ExternalReceiptId { get; set; }

    /// <summary>来源标记。Agent 显式传 <c>Sync</c>，表示数据来自拉取链路（服务端对空值默认置 <c>Api</c>）。</summary>
    public String Source { get; set; }

    /// <summary>收货单行集合（一行对应 IQC 侧一张检验单）。</summary>
    public IList<ReceiptSyncLine> Lines { get; set; } = new List<ReceiptSyncLine>();
}

/// <summary>收货单行契约。</summary>
public class ReceiptSyncLine
{
    /// <summary>收货单行号（同单内唯一）。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号（行级）。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次（同 RC 行复检递增，首次为 1）。</summary>
    public Int32 SequenceNo { get; set; } = 1;

    /// <summary>料号（必填，IQC 侧须已配置已发布的默认检验方案）。</summary>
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

/// <summary>供应商同步契约（API-02，<c>POST /api/integrations/suppliers</c>）。</summary>
public class SupplierSyncItem
{
    /// <summary>供应商编码（自然键，必填）。</summary>
    public String SupplierCode { get; set; }

    /// <summary>供应商名称。</summary>
    public String Name { get; set; }

    /// <summary>英文名。</summary>
    public String EnglishName { get; set; }

    /// <summary>简称。</summary>
    public String ShortName { get; set; }

    /// <summary>ERP 侧启用状态。为空时 IQC 侧新建默认启用、更新保持原值。</summary>
    public Boolean? IsActive { get; set; }
}

/// <summary>料号主数据同步契约（API-03，<c>POST /api/integrations/item-masters</c>）。</summary>
public class ItemMasterSyncItem
{
    /// <summary>料号编码（自然键，必填）。</summary>
    public String ItemCode { get; set; }

    /// <summary>料号名称。</summary>
    public String ItemName { get; set; }

    /// <summary>规格。</summary>
    public String Specification { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>ERP 侧启用状态。为空时 IQC 侧新建默认启用、更新保持原值。</summary>
    public Boolean? IsActive { get; set; }
}

/// <summary>收货单推送结果（对应 <c>ReceiptGenResultDto</c>）。</summary>
public class ReceiptGenResult
{
    /// <summary>是否幂等命中（该单此前已推送过）。</summary>
    public Boolean IsDuplicate { get; set; }

    /// <summary>本次生成的检验单号集合；幂等命中时为空。</summary>
    public List<String> OrderNos { get; set; } = [];
}

/// <summary>主数据批量同步结果（对应 <c>MasterDataSyncService.SyncResult</c>）。</summary>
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

/// <summary>IQC 错误响应体（<c>{"code":400,"message":"..."}</c>）。</summary>
public class ApiError
{
    /// <summary>业务错误码。</summary>
    public Int32 Code { get; set; }

    /// <summary>错误说明。</summary>
    public String Message { get; set; }
}
