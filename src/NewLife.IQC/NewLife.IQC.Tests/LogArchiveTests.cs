using System;
using System.IO;
using System.IO.Compression;
using NewLife.IQC.Web.Background;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>文件日志归档：按文件名日期、入包后删源文件、重复运行不炸。</summary>
public class LogArchiveTests
{
    private static String NewRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), $"iqc-logarchive-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }

    [Fact(DisplayName = "日志归档：只归档过期且文件名带日期的日志")]
    public void Archive_OnlyOldDatedLogs()
    {
        var root = NewRoot();
        try
        {
            var logs = Path.Combine(root, "logs");
            var archive = Path.Combine(root, "archive");
            Directory.CreateDirectory(logs);
            var old = Path.Combine(logs, "2026_01_01.log");
            var recent = Path.Combine(logs, "2026_11_23.log");
            var noDate = Path.Combine(logs, "readme.log");
            File.WriteAllText(old, "old log content");
            File.WriteAllText(recent, "recent log content");
            File.WriteAllText(noDate, "not a dated log");

            var result = LogArchiver.Archive(logs, archive, new DateTime(2026, 11, 23), 30);

            Assert.Equal(1, result.ArchivedFiles);
            Assert.Equal(0, result.AlreadyArchived);
            Assert.Equal(1, result.KeptRecent);
            Assert.Equal(1, result.SkippedUnparsable);
            Assert.Equal(0, result.SkippedLocked);
            Assert.False(File.Exists(old));
            Assert.True(File.Exists(recent));
            Assert.True(File.Exists(noDate));

            using var zip = ZipFile.OpenRead(Path.Combine(archive, "logs-202601.zip"));
            var entry = zip.GetEntry("2026_01_01.log");
            Assert.NotNull(entry);
            using var reader = new StreamReader(entry.Open());
            Assert.Equal("old log content", reader.ReadToEnd());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact(DisplayName = "日志归档：重复运行不重复入包，也不报错")]
    public void Archive_IsIdempotent()
    {
        var root = NewRoot();
        try
        {
            var logs = Path.Combine(root, "logs");
            var archive = Path.Combine(root, "archive");
            Directory.CreateDirectory(logs);
            var old = Path.Combine(logs, "2026_01_01.log");
            File.WriteAllText(old, "old");

            var first = LogArchiver.Archive(logs, archive, new DateTime(2026, 11, 23), 30);

            // 模拟上一轮删源文件失败：同名日志再次出现，应识别为「已入包」并只重试删除。
            File.WriteAllText(old, "old again");
            var second = LogArchiver.Archive(logs, archive, new DateTime(2026, 11, 23), 30);

            Assert.Equal(1, first.ArchivedFiles);
            Assert.Equal(0, second.ArchivedFiles);
            Assert.Equal(1, second.AlreadyArchived);
            Assert.False(File.Exists(old));
            using var zip = ZipFile.OpenRead(Path.Combine(archive, "logs-202601.zip"));
            Assert.Single(zip.Entries);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact(DisplayName = "日志归档：日志目录不存在时安静跳过")]
    public void Archive_MissingDirectory_ReturnsEmpty()
    {
        var root = NewRoot();
        try
        {
            var result = LogArchiver.Archive(Path.Combine(root, "missing"), Path.Combine(root, "archive"),
                new DateTime(2026, 11, 23), 30);

            Assert.Equal(0, result.ArchivedFiles);
            Assert.Null(result.ArchiveDirectory);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
