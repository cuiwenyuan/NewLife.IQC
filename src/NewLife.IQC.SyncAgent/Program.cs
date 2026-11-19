using System;

namespace NewLife.IQC.SyncAgent;

/// <summary>程序入口。</summary>
/// <remarks>
/// 本项目是 <b>取数代理</b>：部署在 ERP/OA 一侧，定时读取其数据库，再把数据推送到 IQC 的对外接口
/// （<c>POST /api/integrations/*</c>，契约见 Doc/17）。它只管搬运，不做业务判定——
/// 建单、方案匹配、抽样、判定口径全部留在 IQC 侧，避免规则变更时两头改。
/// </remarks>
internal class Program
{
    /// <summary>入口。</summary>
    /// <param name="args">
    /// 无参：控制台菜单（1 状态 / 2 安装卸载 / 3 启停 / 4 重启 / 5 循环调试 / s 立即同步 / 0 退出）。
    /// <c>-run</c>：前台运行（调试用）；<c>-install</c> / <c>-uninstall</c>：安装 / 卸载系统服务。
    /// <c>-sync</c>：不启动服务，跑一轮同步后退出（详见 <see cref="SyncAgentService.RunOnce"/>）。
    /// </param>
    /// <returns>进程退出码。仅 <c>-sync</c> 会返回非零：1 有单据级失败，2 链路级失败或配置错误。</returns>
    static Int32 Main(String[] args)
    {
        // -sync 自己接管，不交给框架：自定义命令只挂在控制台菜单上，
        // 命令行是否路由到它属于框架内部规则，不依赖它更稳，退出码也干净。
        if (args.Length > 0 && IsOneShot(args[0]))
        {
            var code = SyncAgentService.RunOnce("命令行");
            Console.WriteLine("退出码：{0}（0 成功 / 1 有单据级失败 / 2 链路级失败）", code);
            return code;
        }

        new SyncAgentService().Main(args);

        return Environment.ExitCode;
    }

    private static Boolean IsOneShot(String arg)
        => arg.Equals("-sync", StringComparison.OrdinalIgnoreCase)
        || arg.Equals("--sync", StringComparison.OrdinalIgnoreCase)
        || arg.Equals("/sync", StringComparison.OrdinalIgnoreCase);
}
