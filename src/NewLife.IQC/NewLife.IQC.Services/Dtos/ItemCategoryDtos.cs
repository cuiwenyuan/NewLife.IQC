using System;

namespace NewLife.IQC.Services.Dtos;

/// <summary>产品分类列表行（Doc/13 v2.0）。</summary>
public class ItemCategoryDto
{
    /// <summary>分类 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>分类名称（即业务码）。</summary>
    public String Name { get; set; }

    /// <summary>默认外观模板 Id；0 = 该类不检。</summary>
    public Int32 DefaultVisualPlanId { get; set; }

    /// <summary>默认尺寸模板 Id；0 = 该类不检。</summary>
    public Int32 DefaultDimensionPlanId { get; set; }

    /// <summary>默认功能模板 Id；0 = 该类不检。</summary>
    public Int32 DefaultFunctionPlanId { get; set; }

    /// <summary>默认外观模板标题（列表展示用，不露裸 Id）。</summary>
    public String VisualPlanTitle { get; set; }

    /// <summary>默认尺寸模板标题。</summary>
    public String DimensionPlanTitle { get; set; }

    /// <summary>默认功能模板标题。</summary>
    public String FunctionPlanTitle { get; set; }

    /// <summary>备注。</summary>
    public String Remark { get; set; }

    /// <summary>是否启用。</summary>
    public Boolean Enable { get; set; }

    /// <summary>排序号。</summary>
    public Int64 SortCode { get; set; }

    /// <summary>引用该分类的料号数。</summary>
    public Int32 ItemCount { get; set; }
}

/// <summary>产品分类新建/改名请求（模板绑定走独立端点）。</summary>
public class ItemCategorySaveDto
{
    /// <summary>分类 Id；0 = 新建。</summary>
    public Int32 Id { get; set; }

    /// <summary>分类名称（必填，唯一）。</summary>
    public String Name { get; set; }

    /// <summary>备注。</summary>
    public String Remark { get; set; }

    /// <summary>是否启用。</summary>
    public Boolean Enable { get; set; } = true;

    /// <summary>排序号。</summary>
    public Int64 SortCode { get; set; }
}

/// <summary>产品分类默认模板绑定请求（ConfigurePlan 权限）。</summary>
public class ItemCategoryPlanDto
{
    /// <summary>分类 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>外观模板 Id；0 = 清空。</summary>
    public Int32 VisualPlanId { get; set; }

    /// <summary>尺寸模板 Id；0 = 清空。</summary>
    public Int32 DimensionPlanId { get; set; }

    /// <summary>功能模板 Id；0 = 清空。</summary>
    public Int32 FunctionPlanId { get; set; }
}

/// <summary>料号产品分类指派请求。</summary>
public class ItemCategoryAssignDto
{
    /// <summary>料号。</summary>
    public String ItemCode { get; set; }

    /// <summary>产品分类 Id；0 = 取消分类。</summary>
    public Int32 CategoryId { get; set; }
}

/// <summary>料号分类冗余名刷新结果。</summary>
public class ItemCategoryRefreshResult
{
    /// <summary>本次实际变更的料号数。</summary>
    public Int32 Updated { get; set; }
}

/// <summary>自建皮肤「料号维护」页的基础字段提交体（模板绑定走方案绑定端点）。</summary>
public class ItemMasterFormDto
{
    /// <summary>料号；0 = 新建（以 ItemCode 唯一）。</summary>
    public Int32 Id { get; set; }

    /// <summary>料号（唯一键，必填）。</summary>
    public String ItemCode { get; set; }

    /// <summary>物料名称。</summary>
    public String ItemName { get; set; }

    /// <summary>规格。</summary>
    public String Specification { get; set; }

    /// <summary>单位。</summary>
    public String Unit { get; set; }

    /// <summary>默认供应商编码。</summary>
    public String DefaultSupplierCode { get; set; }

    /// <summary>产品分类 Id（表单必选）。</summary>
    public Int32 CategoryId { get; set; }

    /// <summary>是否启用。</summary>
    public Boolean Enable { get; set; } = true;
}
