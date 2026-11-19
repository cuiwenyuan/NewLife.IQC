using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NewLife.IQC.Services.Integration;
using NewLife.Log;

namespace NewLife.IQC.Web.Background;

/// <summary>
/// 主数据定时拉取（API-08 / API-09 拉取模式）。默认关闭，由 <c>Iqc:MasterDataPull:Enabled</c> 打开。
/// </summary>
/// <remarks>
/// 与收货单拉取分开成两个宿主服务的原因：主数据变更频率低（默认 60 分钟一轮），
/// 收货单要更勤（默认 30 分钟）；放一个循环里就得取两者最小间隔，白白多打上游接口。
/// <para>
/// 供应商与物料在同一轮里串行拉取，任一条失败只记日志并继续下一条——
/// 物料缺主数据不该把供应商也卡住（各自的失败由各自的返回值/摘要体现）。
/// </para>
/// </remarks>
public class ErpMasterDataPullWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<MasterDataPullOptions> _options;

    /// <summary>实例化主数据拉取后台服务。</summary>
    /// <param name="scopeFactory">作用域工厂。</param>
    /// <param name="options">拉取配置（支持热更新）。</param>
    public ErpMasterDataPullWorker(IServiceScopeFactory scopeFactory, IOptionsMonitor<MasterDataPullOptions> options)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>后台循环。</summary>
    /// <param name="stoppingToken">停止令牌。</param>
    /// <returns>异步任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 与收货单拉取错开首轮（那边 30s，这边 90s），避免启动瞬间两个 HttpClient 同时打上游
        if (!await DelayAsync(TimeSpan.FromSeconds(90), stoppingToken)) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            var options = _options.CurrentValue;
            if (!options.Enabled || !options.IsConfigured)
            {
                if (!await DelayAsync(TimeSpan.FromMinutes(1), stoppingToken)) return;
                continue;
            }

            using (var scope = _scopeFactory.CreateScope())
            {
                var service = scope.ServiceProvider.GetRequiredService<MasterDataPullService>();
                await RunAsync(() => service.PullSuppliersAsync(null, stoppingToken), "供应商", stoppingToken).ConfigureAwait(false);
                await RunAsync(() => service.PullItemMastersAsync(null, stoppingToken), "物料", stoppingToken).ConfigureAwait(false);
            }

            var minutes = options.IntervalMinutes > 0 ? options.IntervalMinutes : 60;
            if (!await DelayAsync(TimeSpan.FromMinutes(minutes), stoppingToken)) return;
        }
    }

    /// <summary>跑一条拉取，异常只记日志不影响另一条。</summary>
    private static async Task RunAsync(Func<Task<MasterDataPullService.PullResult>> action, String label, CancellationToken token)
    {
        try
        {
            var result = await action().ConfigureAwait(false);
            XTrace.WriteLine($"[IQC] {label}主数据定时拉取：{result.Message}");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // 宿主停止，正常退出
        }
        catch (Exception ex)
        {
            XTrace.WriteException(ex);
        }
    }

    /// <summary>可取消的等待，返回 false 表示已请求停止。</summary>
    private static async Task<Boolean> DelayAsync(TimeSpan delay, CancellationToken token)
    {
        try
        {
            await Task.Delay(delay, token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
