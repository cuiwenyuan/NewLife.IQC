using System;
using System.Collections.Generic;

namespace NewLife.IQC.Services.Dtos;

/// <summary>已发布方案摘要（料号维护页与产品分类页共用的「模板候选池」）。</summary>
/// <remarks>两页原先各写一份「已发布 + 启用 + 按编码/版本排序」的投影，2026-12-09 收进
/// <see cref="PlanCatalogService"/>（《22》D2），避免口径漂移。</remarks>
public class PlanOptionDto
{
    /// <summary>方案 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>方案编码。</summary>
    public String PlanCode { get; set; }

    /// <summary>类别：Visual / Dimension / Function。</summary>
    public String Category { get; set; }

    /// <summary>版本号。</summary>
    public Int32 Version { get; set; }

    /// <summary>方案标题。</summary>
    public String Title { get; set; }
}

/// <summary>料号维护页当页数据（Doc/13 §5.2）。</summary>
public class ItemMasterBoardDto
{
    /// <summary>当页料号。</summary>
    public List<ItemMasterBoardItemDto> Items { get; set; } = [];

    /// <summary>命中总数（服务端全量计数）。</summary>
    public Int32 TotalCount { get; set; }

    /// <summary>当前页码。</summary>
    public Int32 PageIndex { get; set; }

    /// <summary>当前页大小。</summary>
    public Int32 PageSize { get; set; }

    /// <summary>未分类料号数。</summary>
    public Int32 UncategorizedCount { get; set; }

    /// <summary>缺外观模板的启用料号数。</summary>
    public Int32 MissingVisualCount { get; set; }

    /// <summary>可选产品分类。</summary>
    public List<ItemMasterCategoryOptionDto> Categories { get; set; } = [];

    /// <summary>可选模板（仅已发布且启用）。</summary>
    public List<PlanOptionDto> Plans { get; set; } = [];

    /// <summary>当前用户能否绑定料号级模板（由控制器按权限位传入，服务不碰安全上下文）。</summary>
    public Boolean CanBindPlans { get; set; }
}

/// <summary>料号维护页的一行料号：基础字段 + 三个槽位 + 已解析的模板标题。</summary>
public class ItemMasterBoardItemDto
{
    /// <summary>料号记录 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>料号编码。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称。</summary>
    public String ItemName { get; set; }

    /// <summary>规格型号。</summary>
    public String Specification { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>默认供应商编码。</summary>
    public String DefaultSupplierCode { get; set; }

    /// <summary>LN 物料组编码（ERP/OA 同步下发，后台只读展示）。</summary>
    public String ItemGroup { get; set; }

    /// <summary>产品分类 Id。</summary>
    public Int32 CategoryId { get; set; }

    /// <summary>产品分类名称。</summary>
    public String CategoryName { get; set; }

    /// <summary>料号级外观模板 Id（0 = 回落分类默认）。</summary>
    public Int32 DefaultVisualPlanId { get; set; }

    /// <summary>料号级尺寸模板 Id（0 = 回落分类默认）。</summary>
    public Int32 DefaultDimensionPlanId { get; set; }

    /// <summary>料号级功能模板 Id（0 = 回落分类默认）。</summary>
    public Int32 DefaultFunctionPlanId { get; set; }

    /// <summary>已解析的外观模板标题（料号例外 → 分类默认；冻结版本也可显示）。</summary>
    public String VisualPlanTitle { get; set; }

    /// <summary>已解析的尺寸模板标题。</summary>
    public String DimensionPlanTitle { get; set; }

    /// <summary>已解析的功能模板标题。</summary>
    public String FunctionPlanTitle { get; set; }

    /// <summary>是否启用。</summary>
    public Boolean Enable { get; set; }
}

/// <summary>料号维护页的产品分类选项。</summary>
public class ItemMasterCategoryOptionDto
{
    /// <summary>分类 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>分类名称。</summary>
    public String Name { get; set; }
}
