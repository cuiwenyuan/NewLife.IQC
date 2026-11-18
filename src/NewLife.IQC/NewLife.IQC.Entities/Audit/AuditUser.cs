using System;

namespace NewLife.IQC.Entities.Audit;

/// <summary>审计操作人快照（用户编号 + 操作人名称 + 来源 IP）。</summary>
/// <remarks>
/// 这是「谁在写数据」的领域快照，**不含任何 ASP.NET Core 或魔方类型**：
/// 实体工程被 Services/Tests 复用，不能反向依赖 Web 层。
/// Web 层在请求入口把它塞进 <see cref="AuditContext"/>，实体在写库前从这里取。
/// </remarks>
public sealed class AuditUser
{
    /// <summary>系统/接口写入的默认身份（用户编号 0）。</summary>
    /// <remarks>
    /// 后台任务、单测、外部接口未声明应用名时都落到这里。
    /// 名称取 <c>system</c> 而不是 null，好处是更新场景不会把上一次的操作人刷成空串，
    /// 界面上也能直接看出「这条不是人录的」。
    /// </remarks>
    public static readonly AuditUser System = new() { UserId = 0, UserName = "system", IP = String.Empty };

    /// <summary>用户编号。0 表示系统/接口写入。</summary>
    public Int32 UserId { get; init; }

    /// <summary>操作人名称（显示名优先，回退登录名）。系统写入为 <c>system</c>，外部接口为 <c>api:{appId}</c>。</summary>
    public String UserName { get; init; }

    /// <summary>来源 IP。取不到时为空串（列已置 NOT NULL，不能用 null 落库）。</summary>
    public String IP { get; init; } = String.Empty;

    /// <summary>按用户编号、名称、IP 构造。</summary>
    /// <param name="userId">用户编号；0 表示系统/接口。</param>
    /// <param name="userName">操作人名称；为空时回退为 <c>system</c>。</param>
    /// <param name="ip">来源 IP；取不到或超长时按空串/截断到 50 字符处理（与列长度一致）。</param>
    /// <returns>审计操作人快照。</returns>
    public static AuditUser Create(Int32 userId, String userName, String ip)
    {
        var name = String.IsNullOrWhiteSpace(userName) ? System.UserName : userName.Trim();

        // 列长度 50：X-Forwarded-For 串联多级代理时可能很长，超长直接截断而不是让插入报错。
        // 取不到 IP 时统一空串：8 个审计列都已置 NOT NULL，null 会直接撞插入失败
        var address = ip?.Trim() ?? String.Empty;
        if (address.Length > 50) address = address.Substring(0, 50);

        return new AuditUser { UserId = userId, UserName = name, IP = address };
    }

    /// <summary>解构，便于 <c>var (userId, userName, ip) = AuditContext.Current;</c> 写法。</summary>
    /// <param name="userId">用户编号。</param>
    /// <param name="userName">操作人名称。</param>
    /// <param name="ip">来源 IP。</param>
    public void Deconstruct(out Int32 userId, out String userName, out String ip)
    {
        userId = UserId;
        userName = UserName;
        ip = IP;
    }

    /// <summary>返回便于日志排查的文本。</summary>
    /// <returns>形如 <c>admin(1)@127.0.0.1</c>。</returns>
    public override String ToString() => $"{UserName}({UserId})" + (String.IsNullOrEmpty(IP) ? "" : "@" + IP);
}
