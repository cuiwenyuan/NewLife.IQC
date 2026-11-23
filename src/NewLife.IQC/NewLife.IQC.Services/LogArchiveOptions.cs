using System;

namespace NewLife.IQC.Services;

/// <summary>
/// 文件日志归档配置（<c>Iqc:LogArchive</c>）。默认关闭，生产按需启用。
/// </summary>
public class LogArchiveOptions
{
    /// <summary>配置节点名。</summary>
    public const String SectionName = "Iqc:LogArchive";

    /// <summary>是否启用归档任务。默认关闭，避免改变现有部署行为。</summary>
    public Boolean Enabled { get; set; }

    /// <summary>要扫描的日志目录列表。相对路径按内容根目录解析。</summary>
    public String[] Directories { get; set; } = [];

    /// <summary>归档目录；为空时使用第一个日志目录下的 Archive 子目录。</summary>
    public String ArchiveDirectory { get; set; }

    /// <summary>超过多少天的日志才归档。默认 30 天。</summary>
    public Int32 RetentionDays { get; set; } = 30;

    /// <summary>归档检查间隔（小时）。默认 24 小时。</summary>
    public Int32 IntervalHours { get; set; } = 24;
}
