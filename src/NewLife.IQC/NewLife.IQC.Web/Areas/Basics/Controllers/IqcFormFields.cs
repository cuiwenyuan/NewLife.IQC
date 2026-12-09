using System;
using System.Collections;
using System.Collections.Generic;
using NewLife.Cube;
using NewLife.Cube.ViewModels;

namespace NewLife.IQC.Web.Areas.Basics.Controllers;

/// <summary>Cube 后台表单字段的候选值配置助手。</summary>
/// <remarks>
/// Cube 的 <c>/meta</c> 会把 <see cref="DataField.DataSource"/> 委托转成了 <c>dataSource</c> 字典，
/// 皮肤 <c>resolveControl</c> 见到字典就把字段渲染成下拉。固定词表（类别/状态/单位）用本助手配置，
/// 不需要改实体特性、不需要改 Model.xml，也不给前端硬编码选项。
/// </remarks>
internal static class IqcFormFields
{
    /// <summary>给新增/编辑表单的同名字段挂候选值。</summary>
    /// <param name="add">新增表单字段集合。</param>
    /// <param name="edit">编辑表单字段集合。</param>
    /// <param name="name">字段名。</param>
    /// <param name="options">键为提交值、值为显示文案。</param>
    public static void Options(FieldCollection add, FieldCollection edit, String name, IDictionary<String, String> options)
    {
        Add(add, name, options);
        Add(edit, name, options);
    }

    /// <summary>给新增/编辑表单的同名字段挂候选值（候选值每次 /meta 请求现取，不缓存过期选项）。</summary>
    /// <param name="add">新增表单字段集合。</param>
    /// <param name="edit">编辑表单字段集合。</param>
    /// <param name="name">字段名。</param>
    /// <param name="loader">候选值加载器。</param>
    public static void Options(FieldCollection add, FieldCollection edit, String name, Func<IDictionary<String, String>> loader)
    {
        Add(add, name, loader);
        Add(edit, name, loader);
    }

    /// <summary>给单个表单字段集合挂候选值。</summary>
    /// <param name="fields">表单字段集合。</param>
    /// <param name="name">字段名。</param>
    /// <param name="options">键为提交值、值为显示文案。</param>
    public static void Add(FieldCollection fields, String name, IDictionary<String, String> options)
        => Add(fields, name, () => options);

    /// <summary>给单个表单字段集合挂候选值加载器。</summary>
    /// <param name="fields">表单字段集合。</param>
    /// <param name="name">字段名。</param>
    /// <param name="loader">候选值加载器，每次 /meta 调用。</param>
    public static void Add(FieldCollection fields, String name, Func<IDictionary<String, String>> loader)
    {
        var field = fields?.GetField(name);
        if (field == null || loader == null) return;

        // Cube 的 DataSourceDelegate 返回非泛型 IDictionary；ToDictionary 会调用它并转成 dataSource 下发。
        // 这里统一转成 Hashtable（忽略大小写），顺便保证不会在静态构造期查库。
        field.DataSource = _ =>
        {
            var table = new Hashtable(StringComparer.OrdinalIgnoreCase);
            var options = loader();
            if (options != null)
                foreach (var item in options)
                    table[item.Key] = item.Value;
            return table;
        };
    }

    /// <summary>把字段标为只读（展示值但不接受手工修改，如发布人）。</summary>
    /// <param name="fields">表单字段集合。</param>
    /// <param name="name">字段名。</param>
    public static void ReadOnly(FieldCollection fields, String name)
    {
        var field = fields?.GetField(name);
        if (field != null) field.ReadOnly = true;
    }

    /// <summary>把字段挂到远程 LOV 值集（大数据量关联表，支持搜索与分页）。</summary>
    /// <remarks>必须同时清掉 <see cref="DataField.DataSource"/>，否则本地字典会抢在 LOV 前面渲染。</remarks>
    /// <param name="add">新增表单字段集合。</param>
    /// <param name="edit">编辑表单字段集合。</param>
    /// <param name="name">字段名。</param>
    /// <param name="lovCode">Cube 值集编码，须以 <c>List.</c> 开头。</param>
    public static void Lov(FieldCollection add, FieldCollection edit, String name, String lovCode)
    {
        SetLov(add, name, lovCode);
        SetLov(edit, name, lovCode);
    }

    private static void SetLov(FieldCollection fields, String name, String lovCode)
    {
        var field = fields?.GetField(name);
        if (field == null) return;
        field.DataSource = null;
        field.LovCode = lovCode;
    }
}
