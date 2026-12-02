using System;
using NewLife.IQC.Entities.Audit;
using NewLife.IQC.Entities.State;

namespace NewLife.IQC.Entities;

/// <summary>检验方案明细的审计字段钩子。</summary>
/// <remarks>
/// <para>与 <c>InspectPlanLine.cs</c>（xcode 生成）分开存放，重新生成实体不会被覆盖。</para>
/// <para>插入/更新前由 <see cref="AuditStamp"/> 统一填充创建侧与更新侧留痕字段，
/// 规则见 <c>Doc/14-业务表审计字段规范.md</c>。业务代码**不要**再手写这几列。</para>
/// <para>同时兜底启停标志 <c>Enable</c> 的默认值（<c>Doc/03</c> §1.2）：未显式赋值时插入补 <c>true</c>。</para>
/// </remarks>
public partial class InspectPlanLine
{
    /// <summary>插入前补齐审计字段（创建侧与更新侧同值）。</summary>
    /// <returns>受影响行数。</returns>
    protected override Int32 OnInsert()
    {
        AuditStamp.Fill(this, true);
        EnableStamp.Fill(this);
        return base.OnInsert();
    }

    /// <summary>更新前刷新最后更新人/时间/IP；创建侧保持不变。</summary>
    /// <returns>受影响行数。</returns>
    protected override Int32 OnUpdate()
    {
        AuditStamp.Fill(this, false);
        return base.OnUpdate();
    }
}
