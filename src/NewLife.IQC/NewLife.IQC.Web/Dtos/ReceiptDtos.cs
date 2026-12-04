using System;
using System.Collections.Generic;
using NewLife.IQC.Contracts;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 收货单提交（API-00 入口，对应 Doc/04 端点 <c>POST /api/receipt</c>）。
/// </summary>
public class ReceiptSubmitDto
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

    /// <summary>外部单据标识（幂等键，重复推送命中已存在收货单）。</summary>
    public String ExternalReceiptId { get; set; }

    /// <summary>来源：Api / Manual。</summary>
    public String Source { get; set; }

    /// <summary>收货单行集合（一行绑定一个 Sequence = 一检验单）。</summary>
    public List<ReceiptLineDto> Lines { get; set; } = new List<ReceiptLineDto>();

    /// <summary>
    /// 映射为跨层契约 <see cref="ReceiptSyncItem"/>。
    /// </summary>
    /// <returns>同步契约（含行）。</returns>
    /// <remarks>
    /// 推送（API-00）与拉取（API-07）共用 <c>ReceiptService.Import</c>，
    /// 契约 → 实体的映射只在服务层写一份；这里只做「Web DTO → 契约」的字段搬运。
    /// <see cref="Source"/> 为空时置为 <c>Api</c>，保持 API-00 原有语义（区分推来的与拉来的单据）。
    /// </remarks>
    public ReceiptSyncItem ToSyncItem()
    {
        var item = new ReceiptSyncItem
        {
            RCNumber = RCNumber,
            PONumber = PONumber,
            SupplierCode = SupplierCode,
            ReceivedQty = ReceivedQty,
            ReceiptDate = ReceiptDate,
            ExternalReceiptId = ExternalReceiptId,
            Source = String.IsNullOrEmpty(Source) ? "Api" : Source
        };

        if (Lines != null)
        {
            foreach (var line in Lines)
            {
                item.Lines.Add(new ReceiptSyncLine
                {
                    RCLineNo = line.RCLineNo,
                    PONumber = line.PONumber,
                    POLineNo = line.POLineNo,
                    SequenceNo = line.SequenceNo,
                    ItemCode = line.ItemCode,
                    ProductionBatchNo = line.ProductionBatchNo,
                    OrderQty = line.OrderQty,
                    ReceivedQty = line.ReceivedQty
                });
            }
        }

        return item;
    }
}

/// <summary>
/// 收货单行提交（对应 <see cref="ReceiptSubmitDto"/> 的 <see cref="ReceiptSubmitDto.Lines"/>）。
/// </summary>
public class ReceiptLineDto
{
    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次（同 RC Line 复检递增）。</summary>
    public Int32 SequenceNo { get; set; }

    /// <summary>物料编码。</summary>
    public String ItemCode { get; set; }

    /// <summary>生产批号（可选，供应商生产批次；用于跨 RC 追溯同一生产批）。</summary>
    public String ProductionBatchNo { get; set; }

    /// <summary>订单行数量。</summary>
    public Int32 OrderQty { get; set; }

    /// <summary>本行实收数量。</summary>
    public Int32 ReceivedQty { get; set; }
}

/// <summary>
/// 收货建单结果见 <see cref="ReceiptGenResult"/>（已收敛到 NewLife.IQC.Contracts，与取数代理共用）。
/// </summary>

/// <summary>
/// 按 RC 号查询收货单的返回结果（录入页「RC 快速带入」用，GET /api/receipt/lookup）。
/// 供用户点选某一行后自动带出料号/供应商/PO 并加载检验方案。
/// </summary>
public class ReceiptLookupDto
{
    /// <summary>收货单号。</summary>
    public String RCNumber { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>供应商名称（主数据查得到时带出，否则为空）。</summary>
    public String SupplierName { get; set; }

    /// <summary>实收总数量。</summary>
    public Int32 ReceivedQty { get; set; }

    /// <summary>收货日期。</summary>
    public DateTime ReceiptDate { get; set; }

    /// <summary>收货状态：Pending / Voided。</summary>
    public String Status { get; set; }

    /// <summary>收货单行列表。</summary>
    public List<ReceiptLookupLineDto> Lines { get; set; } = new List<ReceiptLookupLineDto>();
}

/// <summary>
/// 收货单行查询项（含「是否已有检验单」标记，供前端标红禁用防止重复提交）。
/// </summary>
public class ReceiptLookupLineDto
{
    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次。</summary>
    public Int32 SequenceNo { get; set; }

    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称（主数据查得到时带出，否则为空）。</summary>
    public String ItemName { get; set; }

    /// <summary>生产批号（收货行带入检验单抬头；无则前端可手填）。</summary>
    public String ProductionBatchNo { get; set; }

    /// <summary>订单行数量。</summary>
    public Int32 OrderQty { get; set; }

    /// <summary>本行实收数量。</summary>
    public Int32 ReceivedQty { get; set; }

    /// <summary>该行当前检验次数（复检递增）。</summary>
    public Int32 InspectCount { get; set; }

    /// <summary>该 RC 行 + 当前检验次序是否已有检验单（true 则前端标红禁用）。</summary>
    public Boolean HasInspectionOrder { get; set; }

    /// <summary>已有检验单号（HasInspectionOrder 为 true 时带出）。</summary>
    public String ExistingOrderNo { get; set; }

    /// <summary>该行是否已冻结检验方案版本（ReceiptLine.PlanId&gt;0）。</summary>
    public Boolean HasFrozenPlan { get; set; }
}

/// <summary>
/// 收货单查询页的返回项（GET /api/receipt/query）。
/// 只读全员查询：抬头 + 行明细，每行附带其全部检验单（含复检多张），供前端链接直达。
/// </summary>
public class ReceiptQueryDto
{
    /// <summary>收货单号。</summary>
    public String RCNumber { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>供应商名称（主数据查得到时带出，否则为空）。</summary>
    public String SupplierName { get; set; }

    /// <summary>实收总数量。</summary>
    public Int32 ReceivedQty { get; set; }

    /// <summary>收货日期。</summary>
    public DateTime ReceiptDate { get; set; }

    /// <summary>收货状态：Pending / Voided。</summary>
    public String Status { get; set; }

    /// <summary>来源：Api / Manual。</summary>
    public String Source { get; set; }

    /// <summary>收货单行列表（按行号升序）。</summary>
    public List<ReceiptQueryLineDto> Lines { get; set; } = new List<ReceiptQueryLineDto>();
}

/// <summary>
/// 收货单查询页的行明细项，附带该行全部关联检验单（一次收货 + N 次复检 = N+1 张）。
/// </summary>
public class ReceiptQueryLineDto
{
    /// <summary>收货单行号。</summary>
    public Int32 RCLineNo { get; set; }

    /// <summary>采购订单号。</summary>
    public String PONumber { get; set; }

    /// <summary>采购订单行号。</summary>
    public String POLineNo { get; set; }

    /// <summary>到货序次。</summary>
    public Int32 SequenceNo { get; set; }

    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称（主数据查得到时带出，否则为空）。</summary>
    public String ItemName { get; set; }

    /// <summary>生产批号。</summary>
    public String ProductionBatchNo { get; set; }

    /// <summary>订单行数量。</summary>
    public Int32 OrderQty { get; set; }

    /// <summary>本行实收数量。</summary>
    public Int32 ReceivedQty { get; set; }

    /// <summary>该行全部关联检验单（按创建时间正序；无检验单为空列表）。</summary>
    public List<ReceiptQueryOrderDto> InspectionOrders { get; set; } = new List<ReceiptQueryOrderDto>();
}

/// <summary>
/// 收货单查询页的关联检验单项（链接直达目标的最小信息集）。
/// </summary>
public class ReceiptQueryOrderDto
{
    /// <summary>检验单 Id（前端路由参数）。</summary>
    public Int32 Id { get; set; }

    /// <summary>检验单号。</summary>
    public String OrderNo { get; set; }

    /// <summary>单据状态：Draft/Pending/InProgress/Locked/Completed/Voided。</summary>
    public String Status { get; set; }

    /// <summary>处置结论（审核后才有）。</summary>
    public String Disposition { get; set; }

    /// <summary>检验次序（0=首检，复检递增）。</summary>
    public Int32 InspectCount { get; set; }

    /// <summary>是否已锁定（审核完成）。</summary>
    public Boolean IsLocked { get; set; }
}
