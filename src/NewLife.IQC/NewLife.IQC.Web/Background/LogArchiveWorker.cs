using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NewLife.IQC.Services;
using NewLife.Log;

namespace NewLife.IQC.Web.Background;

/// <summary>
/// 文件日志归档后台任务，默认关闭，由 <c>Iqc:LogArchive:Enabled</c> 打开。
/// </summary>
/// <remarks>
/// 关闭时每分钟只看一次内存配置（不碰磁盘），运维改完 appsettings 不必重启站点。
/// 归档目录未配置时落到各日志目录下的 Archive 子目录，不替用户猜生产日志路径。
/// </remarks>
public class LogArchiveWorker : BackgroundService
{
    private readonly IHostEnvironment _environment;
    private readonly IOptionsMonitor<LogArchiveOptions> _options;

    /// <summary>实例化日志归档后台服务。</summary>
    /// <param name="environment">宿主环境，用于解析相对路径。</param>
    /// <param name="options">归档配置（支持热更新）。</param>
    public LogArchiveWorker(IHostEnvironment environment, IOptionsMonitor<LogArchiveOptions> options)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>后台循环。</summary>
    /// <param name="stoppingToken">停止令牌。</param>
    /// <returns>异步任务。</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 启动后先让开 Cube 初始化与首波请求写日志
        if (!await DelayAsync(TimeSpan.FromSeconds(30), stoppingToken)) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            var options = _options.CurrentValue;
            var directories = (options.Directories ?? []).Where(d => !String.IsNullOrWhiteSpace(d)).ToArray();
            if (!options.Enabled || directories.Length == 0)
            {
                if (!await DelayAsync(TimeSpan.FromMinutes(1), stoppingToken)) return;
                continue;
            }

            try
            {
                var archiveRoot = Resolve(options.ArchiveDirectory);
                foreach (var dir in directories)
                {
                    var logDir = Resolve(dir);
                    var archiveDir = String.IsNullOrWhiteSpace(archiveRoot)
                        ? Path.Combine(logDir, "Archive")
                        : archiveRoot;
                    var result = LogArchiver.Archive(logDir, archiveDir, DateTime.Now, options.RetentionDays);
                    XTrace.WriteLine($"[IQC] 日志归档 {logDir} → {result.ArchiveDirectory}: " +
                        $"新归档 {result.ArchivedFiles}，已入包 {result.AlreadyArchived}，" +
                        $"保留 {result.KeptRecent}，无日期跳过 {result.SkippedUnparsable}，占用跳过 {result.SkippedLocked}");
                }
            }
            catch (Exception ex)
            {
                // 归档失败不能影响宿主，记录后等下一轮
                XTrace.WriteException(ex);
            }

            var hours = options.IntervalHours > 0 ? options.IntervalHours : 24;
            if (!await DelayAsync(TimeSpan.FromHours(hours), stoppingToken)) return;
        }
    }

    /// <summary>相对路径按内容根目录解析，绝对路径原样使用。</summary>
    private String Resolve(String path)
    {
        if (String.IsNullOrWhiteSpace(path)) return String.Empty;
        return Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(_environment.ContentRootPath, path));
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
