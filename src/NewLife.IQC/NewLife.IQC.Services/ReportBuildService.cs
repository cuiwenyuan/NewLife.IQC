using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;

namespace NewLife.IQC.Services;

/// <summary>
/// 报告口径：把检验单/供应商数据汇总为报告结构。
/// </summary>
/// <remarks>
/// <para>2026-12-09 规范审计修正：原先 <c>BuildReport</c> / <c>BuildSupplierReport</c> 写在
/// <c>ReportController</c> 里（控制器 398 行，且直接查库、组装 DTO），与「控制器保持薄壳、规则在 Services」
/// 的约定相反。现在口径落在这里，控制器只负责取单、鉴权与状态码，导出器（Excel/PDF/ZIP）也从同一份结构取材。</para>
/// <para>纯函数、无副作用：不写库、不打日志，便于单测直接断言字段。</para>
/// </remarks>
public static class ReportBuildService
{
    /// <summary>汇总检验单为报告：项级结论 + 逐件不合格计数 + 整批处置。</summary>
    /// <param name="order">已落库的检验单（调用方负责判空与权限）。</param>
    /// <returns>报告结构；无检验项时返回仅含抬头的报告。</returns>
    /// <example>
    /// <code>
    /// var order = InspectionOrder.FindById(orderId);
    /// var report = ReportBuildService.Build(order);
    /// var bytes = ReportExcelExporter.Build(report, ReportLanguage.ZhCN);
    /// </code>
    /// </example>
    public static InspectionReportDto Build(InspectionOrder order)
    {
        if (order == null) throw new ArgumentNullException(nameof(order));

        var items = InspectOrderItem.Finder.FindAllByOrderId(order.Id);
        var reportItems = new List<ReportItemDto>();
        foreach (var it in items)
        {
            var recs = InspectRecord.FindAllByItemId(it.Id);
            var fail = recs.Count(r => r.PassFail == InspectionJudger.Fail);
            reportItems.Add(new ReportItemDto
            {
                InspectItemCode = it.InspectItemCode,
                ItemName = it.ItemName,
                Category = it.Category,
                StdValue = it.StdValue,
                LowerLimit = it.LowerLimit,
                UpperLimit = it.UpperLimit,
                Unit = it.Unit,
                DecimalPlaces = it.DecimalPlaces,
                IncludeUpper = it.IncludeUpper,
                IncludeLower = it.IncludeLower,
                ReferenceValue = it.ReferenceValue,
                Equipment = it.Equipment,
                Ac = it.Ac,
                ItemResult = it.ItemResult,
                IsKeyItem = it.IsKeyItem,
                Basis = it.Basis,
                ForbidConcession = it.ForbidConcession,
                SampleCount = it.SampleCount,
                FailCount = fail
            });
        }

        return new InspectionReportDto
        {
            OrderId = order.Id,
            OrderNo = order.OrderNo,
            RCNumber = order.RCNumber,
            RCLineNo = order.RCLineNo,
            PONumber = order.PONumber,
            POLineNo = order.POLineNo,
            SequenceNo = order.SequenceNo,
            InspectCount = order.InspectCount,
            OriginalOrderNo = order.OriginalOrderNo,
            PlanVersion = order.PlanVersion,
            ItemCode = order.ItemCode,
            // 物料/供应商标名缺失时留空而不是抛错——报告不该因主数据缺失而不可出
            ItemName = ItemMaster.FindByItemCode(order.ItemCode)?.ItemName,
            SupplierCode = order.SupplierCode,
            SupplierName = Supplier.FindBySupplierCode(order.SupplierCode)?.Name,
            SampleMode = order.SampleMode,
            SampleCountVisual = order.SampleCountVisual,
            SampleCountDimension = order.SampleCountDimension,
            SampleCountFunction = order.SampleCountFunction,
            CreateUserName = order.CreateUserName,
            Status = order.Status,
            Disposition = order.Disposition,
            DispositionApprover = order.DispositionApprover,
            DispositionDate = order.DispositionDate == default ? null : order.DispositionDate,
            CreateTime = order.CreateTime,
            SubmitTime = order.SubmitTime == default ? null : order.SubmitTime,
            ItemCount = items.Count,
            FailItemCount = items.Count(i => i.ItemResult == InspectionJudger.Fail),
            Items = reportItems,
            GeneratedAt = DateTime.Now.ToString("o")
        };
    }

    /// <summary>构造供应商 PO Line 层级报告（纯函数，便于单测直接验证隔离边界）。</summary>
    /// <param name="supplierCode">供应商编码，精确匹配，不接受模糊。</param>
    /// <returns>按 PO + 行号 + 物料分组的报告；无数据时空列表。</returns>
    /// <remarks>刻意不返回 SequenceNo、检验项、逐件记录、关键项与内部判定字段，防止供应商反推内部质量逻辑。</remarks>
    public static SupplierReportDto BuildSupplier(String supplierCode)
    {
        var orders = InspectionOrder.Finder.FindAllBySupplierCode(supplierCode);
        var lines = new List<SupplierPoLineReportDto>();

        foreach (var group in orders.GroupBy(o => new { o.PONumber, o.POLineNo, o.ItemCode }))
        {
            var list = group.OrderByDescending(o => o.CreateTime).ToList();
            var latest = list[0];
            lines.Add(new SupplierPoLineReportDto
            {
                PONumber = group.Key.PONumber,
                POLineNo = group.Key.POLineNo,
                ItemCode = group.Key.ItemCode,
                ReportCount = list.Count,
                LatestDisposition = latest.Disposition,
                LatestReportDate = latest.SubmitTime == default ? latest.CreateTime : latest.SubmitTime,
                Reports = list.Select(o => new SupplierReportSummaryDto
                {
                    OrderNo = o.OrderNo,
                    Disposition = o.Disposition,
                    SubmitTime = o.SubmitTime == default ? null : o.SubmitTime
                }).ToList()
            });
        }

        return new SupplierReportDto
        {
            SupplierCode = supplierCode,
            PoLineCount = lines.Count,
            PoLines = lines,
            GeneratedAt = DateTime.Now.ToString("o")
        };
    }
}
