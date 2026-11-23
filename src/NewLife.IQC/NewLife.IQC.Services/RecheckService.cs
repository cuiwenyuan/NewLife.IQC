using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife.IQC.Entities;

namespace NewLife.IQC.Services;

/// <summary>
/// 复检单服务：按原检验单生成同 RC Line 下的下一次检验（InspectCount + 1）。
/// </summary>
/// <remarks>
/// 复检语义（FR-03 / §4.3）：
/// <list type="bullet">
///   <item><description>原单必须已锁定（Completed），未完成的单直接继续录入即可，无需复检。</description></item>
///   <item><description>新单共享同一 RCNumber + RCLineNo，InspectCount 取该 RC Line 现有最大值 + 1。</description></item>
///   <item><description><see cref="InspectionOrder.OriginalOrderNo"/> 指回原单，形成复检链。</description></item>
///   <item><description>检验项按原单快照逐项复制（含标准值/上下限/检具/关键项），逐件网格重置为空、默认合格，不复用原单实测值。</description></item>
///   <item><description>原单数据永久保留，不被修改。</description></item>
/// </list>
/// </remarks>
public class RecheckService
{
    /// <summary>复检单生成结果。</summary>
    public class RecheckResult
    {
        /// <summary>新生成的复检单。</summary>
        public InspectionOrder Order { get; set; }

        /// <summary>原检验单。</summary>
        public InspectionOrder Original { get; set; }
    }

    /// <summary>为指定检验单生成复检单。</summary>
    /// <param name="orderId">原检验单 ID。</param>
    /// <returns>复检单与原单。</returns>
    /// <remarks>
    /// 创建人/创建时间由实体 <c>OnInsert</c> 钩子从 <c>AuditContext</c> 统一填充（见 Doc/14），此处不传参。
    /// </remarks>
    /// <exception cref="IqcBusinessException">原单不存在、未完成或状态不允许复检。</exception>
    public RecheckResult CreateFromOrder(Int32 orderId)
    {
        var original = InspectionOrder.FindByID(orderId);
        if (original == null) throw new IqcBusinessException($"检验单 {orderId} 不存在");

        // 只有已锁定（已完成/已处置）的单才需要复检；进行中的单继续录入即可。
        if (!original.IsLocked)
            throw new IqcBusinessException($"检验单 {original.OrderNo} 尚未完成，无需复检；请直接继续录入或提交");

        if (original.Status == "Voided")
            throw new IqcBusinessException($"检验单 {original.OrderNo} 已作废，不能复检");

        // 同 RC Line 下取最大检验次数 + 1（含历史复检单），避免与唯一索引冲突。
        var siblings = InspectionOrder.FindAllByRCNumberAndRCLineNo(original.RCNumber, original.RCLineNo);
        var nextCount = siblings.Count == 0 ? 2 : siblings.Max(o => o.InspectCount) + 1;
        if (nextCount < 2) nextCount = 2;

        var dal = InspectionOrder.Meta.Session.Dal;
        dal.BeginTransaction(IsolationLevel.ReadCommitted);
        try
        {
            var order = new InspectionOrder
            {
                OrderNo = SamplingService.GenerateOrderNo(),
                RCNumber = original.RCNumber,
                RCLineNo = original.RCLineNo,
                PONumber = original.PONumber,
                POLineNo = original.POLineNo,
                SequenceNo = original.SequenceNo,
                InspectCount = nextCount,
                ItemCode = original.ItemCode,
                SupplierCode = original.SupplierCode,
                PlanID = original.PlanID,
                PlanVersion = original.PlanVersion,
                SampleMode = original.SampleMode,
                SampleCountVisual = original.SampleCountVisual,
                SampleCountDimension = original.SampleCountDimension,
                SampleCountFunction = original.SampleCountFunction,
                Status = "Pending",
                Disposition = "Pending",
                IsLocked = false,
                OriginalOrderNo = original.OrderNo
            };
            order.Insert();

            // 逐项复制标准快照（不含原单实测值），并重建空白逐件网格。
            var items = InspectOrderItem.FindAllByOrderID(original.ID).OrderBy(i => i.OrderNo).ThenBy(i => i.ID).ToList();
            foreach (var src in items)
            {
                var item = new InspectOrderItem
                {
                    OrderID = order.ID,
                    InspectItemCode = src.InspectItemCode,
                    ItemName = src.ItemName,
                    Category = src.Category,
                    Source = src.Source,
                    Equipment = src.Equipment,
                    StdValue = src.StdValue,
                    UpperLimit = src.UpperLimit,
                    LowerLimit = src.LowerLimit,
                    Unit = src.Unit,
                    DecimalPlaces = src.DecimalPlaces,
                    IncludeUpper = src.IncludeUpper,
                    IncludeLower = src.IncludeLower,
                    Ac = src.Ac,
                    IsKeyItem = src.IsKeyItem,
                    ForbidConcession = src.ForbidConcession,
                    DefaultSampleCount = src.DefaultSampleCount,
                    ReferenceValue = src.ReferenceValue,
                    Basis = src.Basis,
                    SampleCount = src.SampleCount,
                    ItemResult = InspectionJudger.Pending,
                    OrderNo = src.OrderNo
                };
                item.Insert();

                var valueType = SamplingService.ResolveValueType(src.Category);
                var grid = SamplingService.CreateRecordGrid(order.ID, item.ID, src.SampleCount, valueType);
                foreach (var rec in grid) rec.Insert();
            }

            dal.Commit();
            return new RecheckResult { Order = order, Original = original };
        }
        catch
        {
            dal.Rollback();
            throw;
        }
    }
}
