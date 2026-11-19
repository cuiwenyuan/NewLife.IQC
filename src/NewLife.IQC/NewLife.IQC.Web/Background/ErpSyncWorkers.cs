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
/// 收货单定时拉取（入向，API-06）。默认关闭，由 <c>Iqc:ReceiptSync:Enabled</c> 打开。
/// </summary>
/// <remarks>
/// 用 <see cref="BackgroundService"/> + <see cref="IServiceScopeFactory"/> 建作用域：
/// 同步服务依赖实体连接与 HTTP 客户端，属 Scoped 生命周期，不能直接被单例宿主服务持有。
/// <para>
/// 关闭状态下每分钟醒一次看配置是否被热更新打开（只读内存配置，不碰数据库，开销可忽略），
/// 这样运维改完 appsettings 不必重启站点。
/// </para>
/// </remarks>
public class ErpReceiptPullWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<ReceiptSyncOptions> _options;

    /// <summary>实例化收货单拉取后台服务。</summary>
    /// <param name="scopeFactory">作用域工厂。</param>
    /// <param name="options">同步配置（支持热更新）。</param>
    public ErpReceiptPullWorker(IServiceScopeFactory scopeFactory, IOptionsMonitor<ReceiptSyncOptions> options)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>后台循环。</summary>
    /// <param name="stoppingToken">停止令牌。</param>
    /// <returns>异步任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 启动后先等一会，避开 Cube 初始化与首个请求的数据库建表/心跳
        if (!await DelayAsync(TimeSpan.FromSeconds(30), stoppingToken)) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            var options = _options.CurrentValue;
            if (!options.Enabled || !options.IsConfigured)
            {
                if (!await DelayAsync(TimeSpan.FromMinutes(1), stoppingToken)) return;
                continue;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ReceiptSyncService>();
                var result = await service.SyncAsync(null, stoppingToken).ConfigureAwait(false);
                XTrace.WriteLine($"[IQC] 收货单定时同步：{result.Message}");
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                // 定时任务异常不能影响宿主，记录后等下一轮
                XTrace.WriteException(ex);
            }

            var minutes = options.IntervalMinutes > 0 ? options.IntervalMinutes : 30;
            if (!await DelayAsync(TimeSpan.FromMinutes(minutes), stoppingToken)) return;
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

/// <summary>
/// 检验结果定时回推（出向，API-07）。默认关闭，由 <c>Iqc:ResultPush:Enabled</c> 打开。
/// </summary>
/// <remarks>与入向独立的循环与间隔，避免一条链路卡住另一条。</remarks>
public class ErpResultPushWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<ResultPushOptions> _options;

    /// <summary>实例化结果回推后台服务。</summary>
    /// <param name="scopeFactory">作用域工厂。</param>
    /// <param name="options">回推配置（支持热更新）。</param>
    public ErpResultPushWorker(IServiceScopeFactory scopeFactory, IOptionsMonitor<ResultPushOptions> options)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>后台循环。</summary>
    /// <param name="stoppingToken">停止令牌。</param>
    /// <returns>异步任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!await DelayAsync(TimeSpan.FromSeconds(60), stoppingToken)) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            var options = _options.CurrentValue;
            if (!options.Enabled || !options.IsConfigured)
            {
                if (!await DelayAsync(TimeSpan.FromMinutes(1), stoppingToken)) return;
                continue;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ResultPushService>();
                var result = await service.PushAsync(null, null, stoppingToken).ConfigureAwait(false);
                XTrace.WriteLine($"[IQC] 检验结果定时回推：{result.Message}");
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                XTrace.WriteException(ex);
            }

            var minutes = options.IntervalMinutes > 0 ? options.IntervalMinutes : 30;
            if (!await DelayAsync(TimeSpan.FromMinutes(minutes), stoppingToken)) return;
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
