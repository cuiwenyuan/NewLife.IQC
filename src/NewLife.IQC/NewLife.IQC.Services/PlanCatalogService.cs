using System;
using System.Collections.Generic;
using System.Linq;
using NewLife.IQC.Entities;
using NewLife.IQC.Services.Dtos;

namespace NewLife.IQC.Services;

/// <summary>已发布方案的候选池投影：料号维护页与产品分类页共用。</summary>
/// <remarks>
/// 两页原先各自写「<c>Status == Published &amp;&amp; Enable</c>、按编码升序、版本降序」的同一段投影，
/// 任一处漏改就会出现「这页能选、那页选不到」。2026-12-09 收进本类（《22》D2）。
/// </remarks>
public class PlanCatalogService
{
    /// <summary>取全部已发布且启用的方案，按编码升序、版本降序。</summary>
    /// <returns>方案选项列表。</returns>
    /// <remarks>调用方若已加载方案全表，请用 <see cref="From"/> 复用，避免整表读两次。</remarks>
    public IList<PlanOptionDto> GetPublishedOptions() => From(InspectPlan.FindAll());

    /// <summary>从已加载的方案集合里筛出「已发布且启用」的候选池。</summary>
    /// <param name="plans">方案集合（可为全表或已过滤集合）。</param>
    /// <returns>方案选项列表。</returns>
    public static IList<PlanOptionDto> From(IEnumerable<InspectPlan> plans)
    {
        if (plans == null) return [];

        return plans
            .Where(e => e.Status == PlanBindingService.StatusPublished && e.Enable)
            .OrderBy(e => e.PlanCode).ThenByDescending(e => e.Version)
            .Select(e => new PlanOptionDto
            {
                Id = e.Id,
                PlanCode = e.PlanCode,
                Category = e.Category,
                Version = e.Version,
                Title = e.Title
            })
            .ToList();
    }
}
