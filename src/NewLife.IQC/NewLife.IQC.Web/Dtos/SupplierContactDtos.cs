using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>供应商联系人看板（对应 <c>GET /api/supplier-contact</c>）。</summary>
public class SupplierContactBoardDto
{
    /// <summary>服务端时间（页面显示「数据截至」）。</summary>
    public String ServerTime { get; set; }

    /// <summary>供应商命中总数（分页前）。</summary>
    public Int32 TotalCount { get; set; }

    /// <summary>当前页码，从 1 开始。</summary>
    public Int32 PageIndex { get; set; }

    /// <summary>当前页大小。</summary>
    public Int32 PageSize { get; set; }

    /// <summary>供应商列表（当前页；含联系人统计，供左侧选择）。</summary>
    public List<SupplierContactSupplierDto> Suppliers { get; set; } = [];

    /// <summary>当前选中供应商的联系人（未选中时为空）。</summary>
    public List<SupplierContactItemDto> Contacts { get; set; } = [];
}

/// <summary>供应商 + 联系人统计。</summary>
public class SupplierContactSupplierDto
{
    /// <summary>供应商编码（自然键）。</summary>
    public String SupplierCode { get; set; }

    /// <summary>供应商名称。</summary>
    public String Name { get; set; }

    /// <summary>联系人数（含停用）。</summary>
    public Int32 ContactCount { get; set; }

    /// <summary>启用联系人数。</summary>
    public Int32 EnabledCount { get; set; }

    /// <summary>主联系人姓名（无则空串）。</summary>
    public String PrimaryName { get; set; }

    /// <summary>主联系人邮箱（无则空串）。</summary>
    public String PrimaryEmail { get; set; }

    /// <summary>是否有可用主联系人（启用且有邮箱）。没有的话报告发送解析不到收件人。</summary>
    public Boolean HasUsablePrimary { get; set; }
}

/// <summary>联系人行。</summary>
public class SupplierContactItemDto
{
    /// <summary>行 Id。</summary>
    public Int32 Id { get; set; }

    /// <summary>供应商编码。</summary>
    public String SupplierCode { get; set; }

    /// <summary>联系人姓名。</summary>
    public String ContactName { get; set; }

    /// <summary>邮箱（发报告用）。</summary>
    public String Email { get; set; }

    /// <summary>电话。</summary>
    public String Phone { get; set; }

    /// <summary>是否主联系人。</summary>
    public Boolean IsPrimary { get; set; }

    /// <summary>是否启用。</summary>
    public Boolean Enable { get; set; }

    /// <summary>创建人。</summary>
    public String CreateUserName { get; set; }

    /// <summary>创建时间。</summary>
    public DateTime CreateTime { get; set; }

    /// <summary>最后更新人。</summary>
    public String UpdateUserName { get; set; }

    /// <summary>最后更新时间。</summary>
    public DateTime UpdateTime { get; set; }
}

/// <summary>联系人保存请求（Id 传 0 表示新增）。</summary>
public class SupplierContactSaveDto
{
    /// <summary>行 Id；0 新增。</summary>
    public Int32 Id { get; set; }

    /// <summary>供应商编码（必填，须在主数据中存在）。</summary>
    public String SupplierCode { get; set; }

    /// <summary>联系人姓名（必填）。</summary>
    public String ContactName { get; set; }

    /// <summary>邮箱；主联系人必填。</summary>
    public String Email { get; set; }

    /// <summary>电话。</summary>
    public String Phone { get; set; }

    /// <summary>是否主联系人（每供应商最多一个）。</summary>
    public Boolean IsPrimary { get; set; }

    /// <summary>是否启用。</summary>
    public Boolean Enable { get; set; } = true;
}

/// <summary>联系人保存结果。</summary>
public class SupplierContactSaveResultDto
{
    /// <summary>落库后的联系人。</summary>
    public SupplierContactItemDto Contact { get; set; }

    /// <summary>附带说明（自动设主联系人、主联系人取消/移交等）。</summary>
    public String Message { get; set; }
}

/// <summary>联系人删除结果。</summary>
public class SupplierContactDeleteResultDto
{
    /// <summary>说明文案（含主联系人移交结果）。</summary>
    public String Message { get; set; }
}
