using System;
using NewLife.IQC.Entities.Audit;
using NewLife.IQC.Entities.State;

namespace NewLife.IQC.Entities;

/// <summary>料号尺寸规格的审计字段钩子。</summary>
/// <remarks>
/// <para>与 <c>ItemDimensionSpec.cs</c>（xcode 生成）分开存放，重新生成实体不会被覆盖。</para>
/// <para>插入/更新前由 <see cref="AuditStamp"/> 统一填充创建侧与更新侧留痕字段，规则见 <c>Doc/09</c>。</para>
/// </remarks>
public partial class ItemDimensionSpec
{
    /// <summary>插入前补齐审计字段。</summary>
    /// <returns>受影响行数。</returns>
    protected override Int32 OnInsert()
    {
        AuditStamp.Fill(this, true);
        EnableStamp.Fill(this);
        return base.OnInsert();
    }

    /// <summary>更新前刷新最后更新人/时间/IP。</summary>
    /// <returns>受影响行数。</returns>
    protected override Int32 OnUpdate()
    {
        AuditStamp.Fill(this, false);
        return base.OnUpdate();
    }
}
