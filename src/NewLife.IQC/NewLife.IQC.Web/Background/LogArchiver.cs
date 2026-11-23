using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;

namespace NewLife.IQC.Web.Background;

/// <summary>单次归档结果，供后台任务写日志与单测断言。</summary>
public class LogArchiveResult
{
    /// <summary>本次新写入压缩包的日志文件数。</summary>
    public Int32 ArchivedFiles { get; set; }

    /// <summary>压缩包里已有、本次只是重试删除源文件的数量。</summary>
    public Int32 AlreadyArchived { get; set; }

    /// <summary>仍在保留期内的日志文件数。</summary>
    public Int32 KeptRecent { get; set; }

    /// <summary>文件名不符合 yyyy_MM_dd.log、无法判断日期而跳过的数量。</summary>
    public Int32 SkippedUnparsable { get; set; }

    /// <summary>已入包但源文件被占用、暂时删不掉的数量（下次会重试）。</summary>
    public Int32 SkippedLocked { get; set; }

    /// <summary>实际使用的归档目录；日志目录不存在时为空。</summary>
    public String ArchiveDirectory { get; set; }
}

/// <summary>
/// 把按日期命名的历史日志（yyyy_MM_dd.log）按月压进 zip，校验入包成功后再删源文件。
/// </summary>
/// <remarks>
/// 不按「修改时间」判断归档，因为日志文件可能被备份/同步工具改过时间；只认文件名里的日期。
/// 文件名不可解析的一律跳过，绝不猜测——误删日志比多留日志严重得多。
/// </remarks>
public static class LogArchiver
{
    /// <summary>日志文件名日期格式。</summary>
    public const String DateFormat = "yyyy_MM_dd";

    /// <summary>归档单个日志目录。</summary>
    /// <param name="logDirectory">日志目录。</param>
    /// <param name="archiveDirectory">归档目录；为空时使用日志目录下的 Archive 子目录。</param>
    /// <param name="now">当前时刻，由调用方注入以便单测固定时间。</param>
    /// <param name="retentionDays">保留天数，严格早于「今天 - N 天」的文件才归档。</param>
    /// <returns>本次归档统计。</returns>
    public static LogArchiveResult Archive(String logDirectory, String archiveDirectory, DateTime now, Int32 retentionDays)
    {
        var result = new LogArchiveResult();
        if (String.IsNullOrWhiteSpace(logDirectory) || !Directory.Exists(logDirectory)) return result;

        archiveDirectory = String.IsNullOrWhiteSpace(archiveDirectory)
            ? Path.Combine(logDirectory, "Archive")
            : Path.GetFullPath(archiveDirectory);
        Directory.CreateDirectory(archiveDirectory);
        result.ArchiveDirectory = archiveDirectory;

        var cutoff = now.Date.AddDays(-retentionDays);
        foreach (var file in Directory.EnumerateFiles(logDirectory, "*.log", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(file);
            var stem = Path.GetFileNameWithoutExtension(file);
            if (!DateTime.TryParseExact(stem, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fileDate))
            {
                result.SkippedUnparsable++;
                continue;
            }
            if (fileDate >= cutoff)
            {
                result.KeptRecent++;
                continue;
            }

            var zipPath = Path.Combine(archiveDirectory, $"logs-{fileDate:yyyyMM}.zip");
            var entryName = name;
            var added = EnsureEntry(zipPath, entryName, file);
            if (added) result.ArchivedFiles++;
            else result.AlreadyArchived++;

            // 入包成功才删源文件；删不掉就留着下次重试，绝不先删后压。
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                result.SkippedLocked++;
            }
            catch (UnauthorizedAccessException)
            {
                result.SkippedLocked++;
            }
        }

        return result;
    }

    /// <summary>确保 zip 中存在该文件；返回 true 表示本次新写入。</summary>
    private static Boolean EnsureEntry(String zipPath, String entryName, String sourceFile)
    {
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Update);
        var existing = archive.GetEntry(entryName);
        if (existing != null) return false;

        // 日志文件可能仍被 XTrace 打开：用 ReadWrite|Delete 共享读进内存，避免锁冲突。
        Byte[] bytes;
        using (var fs = new FileStream(sourceFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var ms = new MemoryStream())
        {
            fs.CopyTo(ms);
            bytes = ms.ToArray();
        }

        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var target = entry.Open();
        target.Write(bytes, 0, bytes.Length);
        return true;
    }
}
