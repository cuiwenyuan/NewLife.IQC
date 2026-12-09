using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>
/// 「检验方案绑定」运维页所需的整屏数据（方案库 + 料号绑定现状），对应 <c>GET /api/plan-binding</c>。
/// </summary>
/// <remarks>一次请求取全量：该页数据规模是主数量级（料号数百、方案数十），分页反而增加交互成本。</remarks>
public class PlanBindingBoardDto
{
    /// <summary>方案库（按编码、版本号倒序）。</summary>
    public List<PlanOptionDto> Plans { get; set; } = [];

    /// <summary>料号及其当前绑定的方案版本。<b>只含当前页</b>（2026-12-09 起服务端分页）。</summary>
    public List<ItemBindingDto> Items { get; set; } = [];

    /// <summary>符合条件的料号总数（分页器用）。</summary>
    public Int32 TotalCount { get; set; }

    /// <summary>当前页码，从 1 开始。</summary>
    public Int32 PageIndex { get; set; }

    /// <summary>当前页大小。</summary>
    public Int32 PageSize { get; set; }

    /// <summary>产品分类及其三张默认模板。</summary>
    public List<CategoryBindingDto> Categories { get; set; } = [];

    /// <summary>服务端时间（页面展示「数据截至」）。</summary>
    public String ServerTime { get; set; }
}

/// <summary>方案库中的一个版本行。</summary>
public class PlanOptionDto
{
    /// <summary>方案版本行 Id（料号指针指向它）。</summary>
    public Int32 Id { get; set; }

    /// <summary>方案编码。</summary>
    public String PlanCode { get; set; }

    /// <summary>模板类别：Visual / Function / Dimension。</summary>
    public String Category { get; set; }

    /// <summary>版本号。</summary>
    public Int32 Version { get; set; }

    /// <summary>状态原文：Draft / Published / Freezed。</summary>
    public String Status { get; set; }

    /// <summary>状态中文名（页面展示用）。</summary>
    public String StatusText { get; set; }

    /// <summary>是否可被料号引用（已发布且启用）。</summary>
    public Boolean Available { get; set; }

    /// <summary>是否启用。</summary>
    public Boolean Enable { get; set; }

    /// <summary>引用该版本的料号数量。</summary>
    public Int32 BindingCount { get; set; }

    /// <summary>发布人。</summary>
    public String Publisher { get; set; }

    /// <summary>最后更新时间。</summary>
    public DateTime UpdateTime { get; set; }
}

/// <summary>料号的方案绑定现状。</summary>
public class ItemBindingDto
{
    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称。</summary>
    public String ItemName { get; set; }

    /// <summary>产品分类 Id；0 表示未分类。</summary>
    public Int32 CategoryId { get; set; }

    /// <summary>产品分类名称（冗余列，不 JOIN）。</summary>
    public String CategoryName { get; set; }

    /// <summary>外观模板槽位：版本 Id / 标签 / 可用性。</summary>
    public SlotBindingDto Visual { get; set; } = new();

    /// <summary>功能模板槽位。</summary>
    public SlotBindingDto Function { get; set; } = new();

    /// <summary>测量模板槽位。</summary>
    public SlotBindingDto Dimension { get; set; } = new();

    /// <summary>是否启用（停用料号仍列出，便于发现历史脏数据）。</summary>
    public Boolean Enable { get; set; }
}

/// <summary>单个模板槽位的绑定现状。</summary>
public class SlotBindingDto
{
    /// <summary>当前绑定方案版本 Id；0 表示未指定（回退产品分类默认或该类不检）。</summary>
    public Int32 PlanId { get; set; }

    /// <summary>当前绑定标签，如 <c>PLAN-VIS v2</c>；未配置为空串。</summary>
    public String PlanLabel { get; set; }

    /// <summary>当前绑定方案的状态；未配置为空串。</summary>
    public String PlanStatus { get; set; }

    /// <summary>是否可用（已发布且启用且类别匹配）。</summary>
    public Boolean PlanAvailable { get; set; }
}

/// <summary>产品分类的三张默认模板绑定现状。</summary>
public class CategoryBindingDto
{
    /// <summary>分类 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>分类名称（即业务码）。</summary>
    public String Name { get; set; }

    /// <summary>外观模板槽位。</summary>
    public SlotBindingDto Visual { get; set; } = new();

    /// <summary>尺寸模板槽位。</summary>
    public SlotBindingDto Dimension { get; set; } = new();

    /// <summary>功能模板槽位。</summary>
    public SlotBindingDto Function { get; set; } = new();
}

/// <summary>发布方案版本的请求体。</summary>
public class PublishPlanDto
{
    /// <summary>要发布的方案版本 Id。</summary>
    public Int32 PlanId { get; set; }
}

/// <summary>批量绑定请求体。</summary>
public class BindPlansDto
{
    /// <summary>绑定变更集合。</summary>
    public List<BindChangeDto> Bindings { get; set; } = [];
}

/// <summary>单条绑定变更。</summary>
public class BindChangeDto
{
    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>模板类别：Visual / Function / Dimension。</summary>
    public String Category { get; set; }

    /// <summary>目标方案版本 Id；0 表示清空该槽位。</summary>
    public Int32 PlanId { get; set; }
}

/// <summary>换版请求体。</summary>
public class RebindPlanDto
{
    /// <summary>原方案版本 Id。</summary>
    public Int32 FromPlanId { get; set; }

    /// <summary>目标方案版本 Id（须已发布且启用）。</summary>
    public Int32 ToPlanId { get; set; }
}

/// <summary>绑定维护操作的结果。</summary>
public class PlanBindingResultDto
{
    /// <summary>可直接展示给用户的结果描述。</summary>
    public String Message { get; set; }

    /// <summary>实际变更行数（发布时表示被冻结的旧版本数）。</summary>
    public Int32 Changed { get; set; }
}
