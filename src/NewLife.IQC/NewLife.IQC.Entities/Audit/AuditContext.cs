using System;
using System.Threading;

namespace NewLife.IQC.Entities.Audit;

/// <summary>审计上下文：保存「当前是谁在写数据」，供实体的审计字段填充使用。</summary>
/// <remarks>
/// <para>为什么用 <see cref="AsyncLocal{T}"/>：写库发生在控制器/服务层的任意深度，
/// 逐层传参会让所有方法签名都多一个审计人参数；异步流内的 <c>AsyncLocal</c> 能自动跨 <c>await</c> 传递，
/// 且请求之间天然隔离（每个请求各有一份）。</para>
/// <para>没有上下文时（后台任务、单测、未登录）返回 <see cref="AuditUser.System"/>，**绝不抛异常** ——
/// 留痕字段缺失不应该阻断业务写入。</para>
/// </remarks>
public static class AuditContext
{
    private static readonly AsyncLocal<AuditUser> _current = new();

    /// <summary>当前审计操作人。未设置时返回系统身份（编号 0、名称 <c>system</c>、IP 为空）。</summary>
    public static AuditUser Current
    {
        get => _current.Value ?? AuditUser.System;
        set => _current.Value = value;
    }

    /// <summary>切换到指定操作人，退出 <c>using</c> 作用域后恢复原值。</summary>
    /// <param name="user">要生效的审计操作人；传 null 表示恢复为系统身份。</param>
    /// <returns>释放时恢复上一个操作人的令牌。</returns>
    /// <remarks>
    /// 典型用法：请求进入时由中间件压入登录用户，退出时自动还原；
    /// 外部接口认证通过后再压一层 <c>api:{appId}</c>，覆盖掉中间件的未登录身份。
    /// </remarks>
    public static IDisposable Push(AuditUser user)
    {
        var previous = _current.Value;
        _current.Value = user;
        return new Restore(previous);
    }

    /// <summary>把上下文临时还原为指定值的令牌。</summary>
    private sealed class Restore : IDisposable
    {
        private readonly AuditUser _previous;

        public Restore(AuditUser previous) => _previous = previous;

        public void Dispose() => _current.Value = _previous;
    }
}
