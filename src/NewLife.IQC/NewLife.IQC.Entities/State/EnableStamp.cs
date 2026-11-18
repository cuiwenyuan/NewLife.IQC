using System;
using XCode;

namespace NewLife.IQC.Entities.State;

/// <summary>启停标志 <c>Enable</c> 的统一写入兜底。</summary>
/// <remarks>
/// <para>为什么需要它：<c>Model.xml</c> 上的 <c>DefaultValue="1"</c> 只作用于数据库 DDL，
/// XCode 的 INSERT 语句会写出全部列，新实体的 CLR 默认值仍是 <c>false</c>——
/// 结果是「新建的记录生下来就是停用」，列表里立刻看不到。必须在写入前兜底。</para>
/// <para>规则：调用方显式赋过值（无论 <c>true</c> 还是 <c>false</c>）一律保留，只有从未赋值时才补 <c>true</c>。
/// 判定依据是 XCode 的脏字段集合，与 <see cref="Audit.AuditStamp"/> 同一套机制。</para>
/// <para>规范见 <c>Doc/03-数据模型设计.md</c> §1.2。</para>
/// </remarks>
public static class EnableStamp
{
    /// <summary>启停标志字段名。</summary>
    public const String FieldName = "Enable";

    /// <summary>插入前确保启停标志有值（默认启用）。</summary>
    /// <param name="entity">待处理实体；为 null 时直接返回。</param>
    public static void Fill(IEntity entity)
    {
        if (entity == null) return;

        // 显式赋过值就尊重调用方（停用是正常操作，不能被"默认启用"冲掉）
        if (entity.IsDirty(FieldName)) return;

        entity.SetItem(FieldName, true);
    }
}
