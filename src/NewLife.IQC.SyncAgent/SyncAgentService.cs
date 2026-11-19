using System;
using System.Threading;
using System.Threading.Tasks;
using NewLife.Agent;
using NewLife.Agent.Command;
using NewLife.IQC.SyncAgent.Config;
using NewLife.IQC.SyncAgent.Erp;
using NewLife.IQC.SyncAgent.Iqc;
using NewLife.IQC.SyncAgent.Sync;
using NewLife.Log;
using NewLife.Threading;

namespace NewLife.IQC.SyncAgent;

/// <summary>IQC 取数同步代理服务。</summary>
/// <remarks>
/// 生命周期由 NewLife.Agent 托管：<c>-install</c> 注册为 Windows 服务 / systemd 守护进程，
/// <c>-run</c> 前台运行，无参进入控制台菜单（其中 <c>s</c> 是本服务注册的「立即同步」）。
/// <para>★ 不要在这里做业务判断。本服务的职责只有：按水位取数 → 转成契约 → 调用 IQC 接口。
/// 建单、方案匹配、抽样、判定全部在 IQC 侧完成，规则调整时本程序不需要重新发布。</para>
/// </remarks>
public class SyncAgentService : ServiceBase
{
    private TimerX _timer;
    private CancellationTokenSource _cts;
    private IqcClient _client;
    private ErpSyncRunner _runner;

    /// <summary>实例化服务。</summary>
    /// <remarks>这里的 ServiceName 只作为配置默认值，之后以 <c>Config/Agent.config</c> 为准。</remarks>
    public SyncAgentService()
    {
        ServiceName = "IQCSyncAgent";
        DisplayName = "IQC 取数同步代理";
        Description = "定时从 ERP/OA 数据库取收货单与主数据，推送到 IQC 系统（API-00/02/03）。";
    }

    /// <summary>服务启动。安装为系统服务后启动执行一次；控制台菜单按 5 进入循环调试也会执行。</summary>
    /// <param name="reason">启动原因。</param>
    public override void StartWork(String reason)
    {
        var set = SyncAgentSetting.Current;

        WriteLog("IQC 地址：{0}", set.IqcServer);
        if (String.IsNullOrEmpty(set.Token)) WriteLog("警告：Token 未配置，调用 IQC 将返回 401");
        if (String.IsNullOrEmpty(set.ErpConnection)) WriteLog("警告：ErpConnection 未配置，取数会失败");

        _cts = new CancellationTokenSource();
        _client = new IqcClient(set);
        _runner = new ErpSyncRunner(set, _client, new SqlErpSource(set), SyncState.Current);

        if (set.ManualOnly)
            WriteLog("ManualOnly=true，定时任务不启动，仅响应菜单 s");
        else
        {
            var minutes = set.Interval > 0 ? set.Interval : 30;
            // 启动 5 秒后先跑一轮，避免重启服务后长时间空转；此后按配置周期执行
            _timer = new TimerX(DoWork, null, 5_000, minutes * 60_000) { Async = true };
            WriteLog("定时同步已启动，周期 {0} 分钟，水位见 Config/SyncState.config", minutes);
        }

        base.StartWork(reason);
    }

    /// <summary>服务停止。释放定时器与连接。</summary>
    /// <param name="reason">停止原因。</param>
    public override void StopWork(String reason)
    {
        _timer?.Dispose();
        _timer = null;

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;

        _client?.Dispose();
        _client = null;
        _runner = null;

        base.StopWork(reason);
    }

    /// <summary>立即执行一轮同步并等待结果（菜单 s 用）。</summary>
    /// <param name="reason">触发来源，写进日志便于区分。</param>
    /// <remarks>异常在这里兜住：控制台菜单线程与定时器线程都不能因为同步失败而中断。</remarks>
    public void SyncNow(String reason)
    {
        var runner = _runner;
        if (runner == null)
        {
            WriteLog("[{0}] 服务尚未启动，无法同步", reason);
            return;
        }

        try
        {
            // 这里同步等待是刻意的：菜单触发要让人看清结果，不留下后台任务与菜单输出互相穿插
            var summary = runner.RunOnceAsync(Token).GetAwaiter().GetResult();
            WriteLog("[{0}] 同步完成：{1}", reason, summary);
        }
        catch (Exception ex)
        {
            WriteLog("[{0}] 同步失败：{1}", reason, ex.Message);
            XTrace.WriteException(ex);
        }
    }

    /// <summary>不启动服务，直接跑一轮同步后返回（命令行 <c>-sync</c> 用）。</summary>
    /// <param name="reason">触发来源。</param>
    /// <returns>0 全部成功；1 有单据级失败；2 链路级失败或配置错误。</returns>
    /// <remarks>
    /// 用途：① 上线前验证 ERP 连接与凭证是否通；② 不想装服务时，用 Windows 计划任务 / cron 调 <c>-sync</c> 当定时器；
    /// ③ 出问题时在机房机器上手工补跑一轮。<b>不会</b>触发正在运行的服务实例，两者互不干扰。
    /// </remarks>
    public static Int32 RunOnce(String reason)
    {
        // 一次性模式没有走框架的服务启动流程，日志组件还是空的；先挂控制台输出，
        // 否则失败时用户只看到一个退出码，什么原因都看不到
        XTrace.UseConsole();

        var set = SyncAgentSetting.Current;

        try
        {
            using var client = new IqcClient(set);
            var runner = new ErpSyncRunner(set, client, new SqlErpSource(set), SyncState.Current);

            var summary = runner.RunOnceAsync().GetAwaiter().GetResult();
            XTrace.WriteLine("[{0}] 同步完成：{1}", reason, summary);

            return summary.FailedCount > 0 ? 1 : 0;
        }
        catch (Exception ex)
        {
            XTrace.WriteLine("[{0}] 同步失败：{1}", reason, ex.Message);
            XTrace.WriteException(ex);

            return 2;
        }
    }

    private void DoWork(Object state)
    {
        // TimerX 已按 Async=true 投递到线程池，这里不能再抛异常，否则会把调度线程带崩
        try
        {
            var summary = _runner.RunOnceAsync(Token).GetAwaiter().GetResult();
            WriteLog("定时同步：{0}", summary);
        }
        catch (Exception ex)
        {
            WriteLog("定时同步失败：{0}", ex.Message);
            XTrace.WriteException(ex);
        }
    }

    private CancellationToken Token => _cts?.Token ?? CancellationToken.None;
}

/// <summary>「立即同步」菜单命令。控制台菜单里按 <c>s</c> 触发。</summary>
/// <remarks>
/// 框架会扫描本程序集里的 <see cref="BaseCommandHandler"/> 派生类并自动注册，无需手工挂菜单。
/// （旧写法 <c>ServiceBase.AddMenu</c> 在 10.x 已标记过时。）
/// <para>命令行的一次性同步不走这里，由 <c>Program.Main</c> 直接接管 <c>-sync</c>——
/// 框架对自定义命令的命令行路由行为不明确，显式处理更可控。</para>
/// </remarks>
public class SyncNowCommand : BaseCommandHandler
{
    /// <summary>实例化命令。</summary>
    /// <param name="service">所属服务实例。</param>
    public SyncNowCommand(ServiceBase service) : base(service)
    {
        Cmd = "sync";
        Description = "立即同步一次";
        ShortcutKey = 's';
    }

    /// <summary>执行命令。</summary>
    /// <param name="args">命令行参数（本命令不接收参数）。</param>
    public override void Process(String[] args) => (Service as SyncAgentService)?.SyncNow("手工触发");
}
