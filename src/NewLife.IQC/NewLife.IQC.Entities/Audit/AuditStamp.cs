using System;
using XCode;

namespace NewLife.IQC.Entities.Audit;

/// <summary>审计字段统一填充器：插入/更新前把创建侧与更新侧共 8 个留痕字段补齐。</summary>
/// <remarks>
/// <para>为什么不用 XCode 内置拦截器：<c>TimeInterceptor</c> 可用，但 <c>UserInterceptor</c>/<c>IPInterceptor</c>
/// 只认 <c>CreateUser</c>/<c>UpdateUser</c> 这一组名字，**不认 <c>CreateUserName</c>/<c>UpdateUserName</c>**；
/// 而本项目要求同时记编号与姓名（姓名冗余存储，用户改名后历史记录保留当时的名字）。
/// 详见 <c>Doc/14-业务表审计字段规范.md</c> §5.1。</para>
/// <para>为什么在 <c>OnInsert</c>/<c>OnUpdate</c> 里做：这两个钩子在 <c>Valid</c> 之后、真正落库之前、且处于事务内，
/// 此时改字段能稳稳写进 INSERT/UPDATE 语句；放在控制器里则必然漏掉后台维护页、外部接口、复检等旁路写入点。</para>
/// </remarks>
public static class AuditStamp
{
    /// <summary>创建人编码字段名。</summary>
    public const String FieldCreateUserId = "CreateUserId";
    /// <summary>创建人名称字段名。</summary>
    public const String FieldCreateUserName = "CreateUserName";
    /// <summary>创建时间字段名。</summary>
    public const String FieldCreateTime = "CreateTime";
    /// <summary>创建 IP 字段名。</summary>
    public const String FieldCreateIP = "CreateIP";
    /// <summary>最后更新人编码字段名。</summary>
    public const String FieldUpdateUserId = "UpdateUserId";
    /// <summary>最后更新人名称字段名。</summary>
    public const String FieldUpdateUserName = "UpdateUserName";
    /// <summary>最后更新时间字段名。</summary>
    public const String FieldUpdateTime = "UpdateTime";
    /// <summary>最后更新 IP 字段名。</summary>
    public const String FieldUpdateIP = "UpdateIP";

    /// <summary>按当前审计上下文填充留痕字段。</summary>
    /// <param name="entity">待填充实体；为 null 时直接返回。</param>
    /// <param name="isNew">true=插入（创建侧与更新侧都写）；false=更新（只刷新更新侧）。</param>
    /// <remarks>
    /// <para><b>插入</b>：8 个字段全部写入，但**调用方显式赋过值的字段保持原样**——
    /// 存量数据导入、单测构造固定时间戳、外部接口显式指定操作人等场景都依赖这一点。
    /// 判定依据是 XCode 的脏字段集合（<see cref="IEntity.IsDirty"/>）。</para>
    /// <para><b>更新</b>：只刷新更新侧 4 个字段，且**无条件覆盖**。
    /// 创建侧坚决不动，这是「创建人/创建时间永不修改」这条语义的唯一保障。</para>
    /// </remarks>
    public static void Fill(IEntity entity, Boolean isNew)
    {
        if (entity == null) return;

        var now = DateTime.Now;
        var user = AuditContext.Current;

        if (isNew)
        {
            FillIfAbsent(entity, FieldCreateUserId, user.UserId);
            FillIfAbsent(entity, FieldCreateUserName, user.UserName);
            FillIfAbsent(entity, FieldCreateTime, now);
            FillIfAbsent(entity, FieldCreateIP, user.IP);

            // 插入瞬间「最后更新」等于「创建」，保持两段信息自洽，避免列表页出现空的更新人列
            FillIfAbsent(entity, FieldUpdateUserId, user.UserId);
            FillIfAbsent(entity, FieldUpdateUserName, user.UserName);
            FillIfAbsent(entity, FieldUpdateTime, now);
            FillIfAbsent(entity, FieldUpdateIP, user.IP);
        }
        else
        {
            entity.SetItem(FieldUpdateUserId, user.UserId);
            entity.SetItem(FieldUpdateUserName, user.UserName);
            entity.SetItem(FieldUpdateTime, now);
            entity.SetItem(FieldUpdateIP, user.IP);
        }
    }

    /// <summary>字段未被调用方显式赋值时才写入。</summary>
    /// <param name="entity">待填充实体。</param>
    /// <param name="name">字段名。</param>
    /// <param name="value">字段值。</param>
    /// <remarks>
    /// 「显式赋过 null」视同未赋值：8 个审计列已置 NOT NULL，
    /// 保留调用方塞进来的 null 会让整条 INSERT 直接失败，代价远大于覆盖一个没有任何信息量的空值。
    /// </remarks>
    private static void FillIfAbsent(IEntity entity, String name, Object value)
    {
        if (entity.IsDirty(name) && entity[name] != null) return;

        entity.SetItem(name, value);
    }
}
