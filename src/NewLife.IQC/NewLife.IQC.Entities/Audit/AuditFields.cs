using System;

namespace NewLife.IQC.Entities.Audit;

/// <summary>审计留痕字段清单：供 Cube 表单规则统一移除用。</summary>
/// <remarks>
/// <para>为什么需要：魔方 CRUD 页的新增/编辑表单默认会把 <c>Create*</c>/<c>Update*</c> 8 个留痕字段
/// 渲染成可编辑控件——创建信息不该由人改，更新信息由 <see cref="AuditStamp"/> 按当前上下文
/// （当前用户/IP/时间）统一填充。且编辑表单里显式改 <c>CreateTime</c> 会被落库保留
/// （<c>AuditStamp.Fill(false)</c> 更新侧只动 Update*、创建侧「不动」= 保留传入脏值），是真实数据风险。</para>
/// <para>使用方：Areas/Basics 下各 <c>EntityController</c> 的 static ctor
/// （兼容字段表单规则，见 Doc/09 §11）；列表页已由 <c>RemoveCreateField().RemoveUpdateField()</c> 覆盖。</para>
/// </remarks>
public static class AuditFields
{
    /// <summary>审计留痕 8 字段名（创建侧 4 + 更新侧 4），顺序与 <see cref="AuditStamp"/> 常量一致。</summary>
    public static readonly String[] StampFields =
    [
        AuditStamp.FieldCreateUserId,
        AuditStamp.FieldCreateUserName,
        AuditStamp.FieldCreateTime,
        AuditStamp.FieldCreateIP,
        AuditStamp.FieldUpdateUserId,
        AuditStamp.FieldUpdateUserName,
        AuditStamp.FieldUpdateTime,
        AuditStamp.FieldUpdateIP,
    ];
}
