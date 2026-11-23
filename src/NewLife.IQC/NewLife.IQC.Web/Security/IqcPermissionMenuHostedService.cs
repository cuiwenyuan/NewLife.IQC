using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using NewLife.Log;

namespace NewLife.IQC.Web.Security;

/// <summary>
/// 启动时幂等登记 IQC 业务权限资源菜单（隐藏菜单，供 Cube「角色管理」授权使用）。
/// </summary>
/// <remarks>
/// <para>为什么用 <see cref="IHostedService"/> 而不是在 <c>Program.cs</c> 里直接写一行：
/// 宿主启动的早期阶段 <c>Menu</c> 实体（Membership）可能还没完成数据库初始化，直接调用会抛异常；
/// HostedService 在应用管道就绪后执行，此时 Membership 一定可用。</para>
/// <para>登记失败只记日志、不阻止启动 —— 权限解析会自动回退到角色名映射（见 <see cref="CurrentUser.HasPermission"/>）。</para>
/// </remarks>
public sealed class IqcPermissionMenuHostedService : IHostedService
{
    /// <summary>启动时登记权限菜单。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var created = IqcPermissionCatalog.EnsureMenus();
        if (created > 0) XTrace.WriteLine("[IQC] 权限资源菜单登记完成：新建 {0} 条", created);

        return Task.CompletedTask;
    }

    /// <summary>停止时无需处理。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
