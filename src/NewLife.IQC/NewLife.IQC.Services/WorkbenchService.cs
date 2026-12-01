using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using XCode;

namespace NewLife.IQC.Services;

/// <summary>
/// 工作台汇总：把「待办类」数量一次算好，供首页卡片与工作台标签页使用。
/// </summary>
/// <remarks>
/// <para>
/// 口径（与 Doc/04 §4.1 的四张卡片对齐，另补草稿数）：
/// <list type="bullet">
/// <item><b>待检</b>：<c>Status=Pending</c> —— 收货建单已预建、尚未开始录入；</item>
/// <item><b>检验中</b>：<c>Status=InProgress</c> —— 已开始录入（含继续检验）；</item>
/// <item><b>草稿</b>：<c>Status=Draft</c> —— 中途存的草稿，可续录；</item>
/// <item><b>待审核</b>：<c>Status=Review</c> —— 系统已判定、等人工核处置结论；</item>
/// <item><b>本周不合格</b>：<c>Disposition=Reject</c> 且创建时间在本周一之后（按中文习惯周一为一周起点）；</item>
/// <item><b>待发送报告</b>：已完成（<c>Completed</c>）且没有任何成功发送记录的批次。</item>
/// </list>
/// </para>
/// <para>
/// 计数一律走 <c>FindCount</c> 让数据库算，不把整表拉进内存；只有「待发送报告」需要把已完成单与
/// 成功发送记录做差集，故仅取这两组的主键与单号。
/// </para>
/// </remarks>
public class WorkbenchService
{
    /// <summary>待检数量。</summary>
    public Int32 CountPending() => CountStatus("Pending");

    /// <summary>检验中数量。</summary>
    public Int32 CountInProgress() => CountStatus("InProgress");

    /// <summary>草稿数量。</summary>
    public Int32 CountDraft() => CountStatus("Draft");

    /// <summary>待审核数量。</summary>
    public Int32 CountReview() => CountStatus("Review");

    /// <summary>本周不合格批次数量（拒收口径，周一为起点）。</summary>
    /// <param name="now">当前时间（便于测试传入固定值）。</param>
    public Int32 CountWeekReject(DateTime now)
    {
        var monday = StartOfWeek(now);
        return (Int32)InspectionOrder.FindCount(InspectionOrder.Col.Disposition == "Reject"
            & InspectionOrder.Col.CreateTime >= monday
            & InspectionOrder.Col.Status != "Voided");
    }

    /// <summary>待发送报告数量：已完成但从未发送成功的批次。</summary>
    public Int32 CountUnsentReport()
    {
        var completed = InspectionOrder.FindAll(InspectionOrder.Col.Status == "Completed");
        if (completed.Count == 0) return 0;

        // 只取成功发送过的单号，失败记录不算「已发送」
        var sent = SendLog.FindAll(SendLog.Col.Status == "Success")
            .Select(e => e.OrderNo)
            .Where(e => !e.IsNullOrEmpty())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return completed.Count(e => !sent.Contains(e.OrderNo));
    }

    /// <summary>汇总当前工作台数字。</summary>
    /// <param name="now">当前时间（便于测试传入固定值）。</param>
    public WorkbenchSummary GetSummary(DateTime now) => new()
    {
        Pending = CountPending(),
        InProgress = CountInProgress(),
        Draft = CountDraft(),
        Review = CountReview(),
        WeekReject = CountWeekReject(now),
        UnsentReport = CountUnsentReport()
    };

    /// <summary>取指定周的周一 00:00（中文习惯：周一为一周起点）。</summary>
    /// <param name="time">参考时间。</param>
    public static DateTime StartOfWeek(DateTime time)
    {
        var day = time.Date;
        var offset = ((Int32)day.DayOfWeek + 6) % 7;   // 周一=0 … 周日=6
        return day.AddDays(-offset);
    }

    /// <summary>按状态计数（<c>FindCount</c> 返回 Int64，这里收敛为 Int32 与接口契约一致）。</summary>
    private static Int32 CountStatus(String status)
        => (Int32)InspectionOrder.FindCount(InspectionOrder.Col.Status == status);

    /// <summary>工作台汇总结果。</summary>
    public class WorkbenchSummary
    {
        /// <summary>待检（已生成检验单、未开始录入）。</summary>
        public Int32 Pending { get; set; }

        /// <summary>检验中。</summary>
        public Int32 InProgress { get; set; }

        /// <summary>草稿（可续录）。</summary>
        public Int32 Draft { get; set; }

        /// <summary>待审核。</summary>
        public Int32 Review { get; set; }

        /// <summary>本周不合格批次（拒收口径）。</summary>
        public Int32 WeekReject { get; set; }

        /// <summary>待发送报告（已完成且未发送成功）。</summary>
        public Int32 UnsentReport { get; set; }
    }
}
