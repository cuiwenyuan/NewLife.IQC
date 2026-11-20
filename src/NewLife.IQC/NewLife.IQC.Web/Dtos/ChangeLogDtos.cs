using System;
using System.Collections.Generic;

namespace NewLife.IQC.Web.Dtos;

/// <summary>变更日志查询条件（FR-11）。</summary>
public class ChangeLogQueryDto
{
    /// <summary>对象类型（精确，如 InspectionOrder）。</summary>
    public String ObjectType { get; set; }

    /// <summary>对象 ID（精确）。</summary>
    public String ObjectID { get; set; }

    /// <summary>字段名（精确；<c>*</c> 表示整对象事件）。</summary>
    public String FieldName { get; set; }

    /// <summary>操作人（模糊）。</summary>
    public String Operator { get; set; }

    /// <summary>操作时间起（含）。</summary>
    public DateTime? DateFrom { get; set; }

    /// <summary>操作时间止（不含）。</summary>
    public DateTime? DateTo { get; set; }

    /// <summary>页码，从 1 开始。</summary>
    public Int32 PageIndex { get; set; } = 1;

    /// <summary>每页条数，默认 20，上限 200。</summary>
    public Int32 PageSize { get; set; } = 20;
}

/// <summary>变更日志行。</summary>
public class ChangeLogItemDto
{
    /// <summary>日志编号。</summary>
    public Int64 ID { get; set; }

    /// <summary>对象类型。</summary>
    public String ObjectType { get; set; }

    /// <summary>对象 ID（检验单为数字 ID，料号为 ItemCode）。</summary>
    public String ObjectID { get; set; }

    /// <summary>字段名；<c>*</c> 表示整对象事件（如删除）。</summary>
    public String FieldName { get; set; }

    /// <summary>旧值。</summary>
    public String OldValue { get; set; }

    /// <summary>新值。</summary>
    public String NewValue { get; set; }

    /// <summary>操作人。</summary>
    public String Operator { get; set; }

    /// <summary>操作时间。</summary>
    public DateTime OperateTime { get; set; }

    /// <summary>来源 IP。</summary>
    public String Ip { get; set; }
}

/// <summary>变更日志筛选项（供页面下拉，避免前端硬编码字段清单）。</summary>
public class ChangeLogOptionsDto
{
    /// <summary>对象类型列表。</summary>
    public List<String> ObjectTypes { get; set; } = [];

    /// <summary>对象类型 → 留痕字段。</summary>
    public Dictionary<String, List<String>> Fields { get; set; } = [];
}
