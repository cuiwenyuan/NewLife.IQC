using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace NewLife.IQC.Web.Reporting;

/// <summary>报告导出格式。</summary>
public static class ReportFormatKind
{
    /// <summary>Excel 工作簿。</summary>
    public const String Excel = "xlsx";

    /// <summary>PDF 文档。</summary>
    public const String Pdf = "pdf";

    /// <summary>打包下载。</summary>
    public const String Zip = "zip";

    /// <summary>解析并规范化格式参数。</summary>
    /// <param name="format">请求的格式。</param>
    /// <returns>规范化后的格式；无法识别返回 null。</returns>
    public static String Parse(String format)
    {
        if (String.IsNullOrWhiteSpace(format)) return Excel;

        return format.Trim().ToLowerInvariant() switch
        {
            "xlsx" or "excel" => Excel,
            "pdf" => Pdf,
            _ => null
        };
    }

    /// <summary>取 MIME 类型。</summary>
    /// <param name="format">格式。</param>
    /// <returns>Content-Type。</returns>
    public static String ContentType(String format) => format switch
    {
        Pdf => "application/pdf",
        Zip => "application/zip",
        _ => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
    };
}

/// <summary>
/// 报告文件打包（批量导出 ZIP）。
/// </summary>
/// <remarks>
/// 用 BCL 的 <see cref="ZipArchive"/> 直接写内存流，不落临时文件：
/// 报告是敏感质量记录，避免在磁盘留下可被误取的中转文件。
/// </remarks>
public static class ReportPackage
{
    /// <summary>把多个文件打成 zip 字节流。</summary>
    /// <param name="files">文件名 + 内容集合。</param>
    /// <returns>zip 字节流。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="files"/> 为 null。</exception>
    public static Byte[] Zip(IEnumerable<(String Name, Byte[] Content)> files)
    {
        if (files == null) throw new ArgumentNullException(nameof(files));

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            var used = new HashSet<String>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, content) in files)
            {
                if (content == null) continue;

                // 同名文件（如同一单号导两次）自动加序号，避免 ZipArchive 抛重复条目异常
                var entryName = MakeUnique(name, used);
                var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                using var stream = entry.Open();
                stream.Write(content, 0, content.Length);
            }
        }

        return ms.ToArray();
    }

    private static String MakeUnique(String name, HashSet<String> used)
    {
        var fileName = String.IsNullOrWhiteSpace(name) ? "report" : name;
        if (used.Add(fileName)) return fileName;

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (var i = 2; i < 10000; i++)
        {
            var candidate = $"{stem}({i}){ext}";
            if (used.Add(candidate)) return candidate;
        }

        return $"{stem}({Guid.NewGuid():N}){ext}";
    }
}
