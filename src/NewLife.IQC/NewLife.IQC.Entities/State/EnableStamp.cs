using System;
using XCode;

namespace NewLife.IQC.Entities.State;

/// <summary>启用标志 <c>Enable</c> 与通用标志字段 <c>Enabled</c> 的统一写入兜底。</summary>
/// <remarks>
/// <para>为什么需要它：<c>Model.xml</c> 上的 <c>DefaultValue="1"</c> 只作用于数据库 DDL，
/// XCode 的 INSERT 语句会写出全部列，新实体的 CLR 默认值仍是 <c>false</c> / <c>0</c>——
/// 结果是「新建的记录生下来就是停用」，列表里立刻看不到。必须在写入前兜底。</para>
/// <para>规则：调用方显式赋过值一律保留，只有从未赋值时才补默认值。
/// 判定依据是 XCode 的脏字段集合，与 <see cref="Audit.AuditStamp"/> 同一套机制。</para>
/// <para><c>Enable</c>（bit，IQC 业务启停标志）与 <c>Enabled</c>（tinyint，通用标志字段）是两套独立字段，
/// 各自只兜自己的默认值、互不联动；业务侧改动 <c>Enable</c> 不会改写 <c>Enabled</c>，反之亦然。
/// <c>SortCode</c>/<c>Deleted</c> 的 CLR 默认值恰好是 0，无需兜底。</para>
/// <para>规范见 <c>Doc/03-数据模型设计.md</c> §1.2 与 <c>Doc/14</c> §2。</para>
/// </remarks>
public static class EnableStamp
{
    /// <summary>IQC 业务启停标志字段名。</summary>
    public const String FieldName = "Enable";

    /// <summary>通用标志启用字段名（tinyint，独立于 <see cref="FieldName"/>）。</summary>
    public const String FieldNameEnabled = "Enabled";

    /// <summary>插入前确保启用标志有值（默认启用）。</summary>
    /// <param name="entity">待处理实体；为 null 时直接返回。</param>
    public static void Fill(IEntity entity)
    {
        if (entity == null) return;

        // 显式赋过值就尊重调用方（停用是正常操作，不能被"默认启用"冲掉）
        if (!entity.IsDirty(FieldName)) entity.SetItem(FieldName, true);

        // 通用标志字段同样兜底为 1；与 Enable 完全独立，不互相改写
        if (!entity.IsDirty(FieldNameEnabled)) entity.SetItem(FieldNameEnabled, (Byte)1);
    }
}
