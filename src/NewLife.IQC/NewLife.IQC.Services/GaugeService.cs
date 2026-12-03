using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;

namespace NewLife.IQC.Services;

/// <summary>量具台账查询与校验状态服务（Doc/27，C-6）。</summary>
/// <remarks>
/// 台账量级小（几十～几百行），查询一律走整表实体缓存后内存过滤，不拼条件——
/// 与 <c>ItemMasterController</c> 关键字过滤同一取舍。
/// <para>
/// 校准状态口径与提交端硬拦截（<c>InspectionOrderSubmitService.Validate</c>）一致：
/// <b>过期 / 非在用 → 拒绝</b>，<b>未登记到期日 → 放行但提示</b>（推动补录台账，不卡现场检验）。
/// </para>
/// </remarks>
public class GaugeService
{
    /// <summary>临期窗口（天）：到期前 30 天内标记 expiring，下拉标黄提醒安排校准。</summary>
    public const Int32 ExpiringDays = 30;

    /// <summary>解析校准状态（下拉徽标与统计条共用口径）。</summary>
    /// <param name="next">下次校准到期日（可空；XCode 实体列是非空 DateTime，DB NULL 落为 MinValue，取数处已换算）。</param>
    /// <param name="today">基准日（调用方传 <c>DateTime.Today</c>，测试可注入）。</param>
    /// <returns>valid 正常 / expiring 临期 / expired 已过期 / none 未登记。</returns>
    public static String ResolveCalState(DateTime? next, DateTime today)
    {
        if (!next.HasValue) return "none";
        if (next.Value.Date < today) return "expired";
        if (next.Value.Date <= today.AddDays(ExpiringDays)) return "expiring";

        return "valid";
    }

    /// <summary>实体侧校准日期换算：MinValue（DB NULL）视为未登记，其余原样带出。</summary>
    private static DateTime? Normalize(DateTime value) => value.Year < 2000 ? null : (DateTime?)value;

    /// <summary>检具下拉数据源：启用且在用（Status=InUse）的量具，按编号升序，带校准状态。</summary>
    /// <returns>选项集合；台账为空返回空集合（前端下拉退化成手输，与改造前等价）。</returns>
    public IList<GaugeOptionDto> GetOptions()
        => Gauge.FindAll()
            .Where(g => g.Enable && String.Equals(g.Status, "InUse", StringComparison.OrdinalIgnoreCase))
            .OrderBy(g => g.GaugeCode)
            .Select(g => new
            {
                g.GaugeCode,
                g.Name,
                g.Range,
                Next = Normalize(g.NextCalibrationDate)
            })
            .Select(g => new GaugeOptionDto
            {
                GaugeCode = g.GaugeCode,
                Name = g.Name,
                Range = g.Range,
                NextCalibrationDate = g.Next,
                CalState = ResolveCalState(g.Next, DateTime.Today)
            })
            .ToList();

    /// <summary>台账统计（Doc/27 决议③）：在用 / 30 天内到期 / 已过期。</summary>
    /// <returns>统计数字；未登记到期日的在用量具只计入 <see cref="GaugeStatsDto.InUse"/>。</returns>
    public GaugeStatsDto GetStats()
    {
        var inUse = Gauge.FindAll()
            .Where(g => g.Enable && String.Equals(g.Status, "InUse", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var today = DateTime.Today;
        return new GaugeStatsDto
        {
            InUse = inUse.Count,
            Expiring30 = inUse.Count(g => g.NextCalibrationDate.Year >= 2000
                && g.NextCalibrationDate.Date >= today
                && g.NextCalibrationDate.Date <= today.AddDays(ExpiringDays)),
            Expired = inUse.Count(g => g.NextCalibrationDate.Year >= 2000 && g.NextCalibrationDate.Date < today)
        };
    }
}
