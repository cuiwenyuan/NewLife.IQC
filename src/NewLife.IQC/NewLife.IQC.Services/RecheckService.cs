using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;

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

    /// <summary>
    /// 发起复检（对外入口）：校验原单状态与并行复检约束后生成复检单。
    /// </summary>
    /// <param name="id">原检验单 Id。</param>
    /// <returns>
    /// 复检单摘要；原单不存在返回 <see cref="ServiceStatus.NotFound"/>，
    /// 已作废 / 未完成 / 已有未完成复检单返回 <see cref="ServiceStatus.Conflict"/>。
    /// </returns>
    /// <remarks>
    /// 与 <see cref="CreateFromOrder"/> 的分工：这里做「能不能复检」的判定并把异常语义转成结果对象，
    /// 那里只管「怎么生成」。控制器因此不需要再写一遍状态校验。
    /// </remarks>
    public ServiceResult<RecheckResultDto> Recheck(Int32 id)
    {
        var original = InspectionOrder.FindById(id);
        if (original == null)
            return ServiceResult<RecheckResultDto>.NotFound($"检验单 {id} 不存在");

        if (original.Status == "Voided")
            return ServiceResult<RecheckResultDto>.Conflict("已作废的检验单不能复检");
        if (!original.IsLocked)
            return ServiceResult<RecheckResultDto>.Conflict("检验单尚未完成，请直接继续录入或提交，无需复检");

        // 同一 RC Line 已有未完成的复检单时，禁止再开新复检，避免并行两单。
        var pending = InspectionOrder.Finder.FindAllByRCNumberAndRCLineNo(original.RCNumber, original.RCLineNo)
            .FirstOrDefault(o => !o.IsLocked && o.Status != "Voided" && o.InspectCount > original.InspectCount);
        if (pending != null)
            return ServiceResult<RecheckResultDto>.Conflict($"已存在未完成的复检单 {pending.OrderNo}，请先完成后再复检");

        var result = CreateFromOrder(id);

        return ServiceResult<RecheckResultDto>.Ok(new RecheckResultDto
        {
            OrderId = result.Order.Id,
            OrderNo = result.Order.OrderNo,
            InspectCount = result.Order.InspectCount,
            OriginalOrderNo = result.Original.OrderNo
        });
    }

    /// <summary>为指定检验单生成复检单。</summary>
    /// <param name="orderId">原检验单 Id。</param>
    /// <returns>复检单与原单。</returns>
    /// <remarks>
    /// 创建人/创建时间由实体 <c>OnInsert</c> 钩子从 <c>AuditContext</c> 统一填充（见 Doc/09），此处不传参。
    /// </remarks>
    /// <exception cref="IqcBusinessException">原单不存在、未完成或状态不允许复检。</exception>
    /// <exception cref="IqcBusinessException">参数或状态不满足业务规则时抛出；Web 层统一映射为 400。</exception>
    public RecheckResult CreateFromOrder(Int32 orderId)
    {
        var original = InspectionOrder.FindById(orderId);
        if (original == null) throw new IqcBusinessException($"检验单 {orderId} 不存在");

        // 只有已锁定（已完成/已处置）的单才需要复检；进行中的单继续录入即可。
        if (!original.IsLocked)
            throw new IqcBusinessException($"检验单 {original.OrderNo} 尚未完成，无需复检；请直接继续录入或提交");

        if (original.Status == "Voided")
            throw new IqcBusinessException($"检验单 {original.OrderNo} 已作废，不能复检");

        // 同 RC Line 下取最大检验次数 + 1（含历史复检单），避免与唯一索引冲突。
        var siblings = InspectionOrder.Finder.FindAllByRCNumberAndRCLineNo(original.RCNumber, original.RCLineNo);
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
                PlanId = original.PlanId,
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
            var items = InspectOrderItem.Finder.FindAllByOrderId(original.Id).OrderBy(i => i.OrderNo).ThenBy(i => i.Id).ToList();
            foreach (var src in items)
            {
                var item = new InspectOrderItem
                {
                    OrderId = order.Id,
                    InspectItemCode = src.InspectItemCode,
                    ItemName = src.ItemName,
                    Category = src.Category,
                    Source = src.Source,
                    Equipment = src.Equipment,
                    // 复检沿用原单所选量具；提交时仍按台账状态与校准有效期重新校验（Doc/19）
                    GaugeCode = src.GaugeCode,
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
                var grid = SamplingService.CreateRecordGrid(order.Id, item.Id, src.SampleCount, valueType);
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
