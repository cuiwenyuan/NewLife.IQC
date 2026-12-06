using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Fonts;
using NewLife.IQC.Services;

namespace NewLife.IQC.Web.Reporting;

/// <summary>
/// 报告 PDF 的中文字体解析器：从系统字体目录加载单一 TTF 文件并注册给 PDFsharp。
/// </summary>
/// <remarks>
/// <para>
/// 为什么自己写：PDFsharp 不会自动嵌入中文字体，<c>XFont("宋体", 10)</c> 直接抛「字体未找到」。
/// 必须提供 <see cref="IFontResolver"/> 给出字体字节流。
/// </para>
/// <para>
/// **只接受单文件 TTF，不接受 TTC 字体集**：PDFsharp 对 TrueType Collection 的解析支持不稳定，
/// 万一取到错误子字体位置会画出乱码；因此候选清单只列 .ttf。
/// 内网 Windows Server 中文版一般自带 <c>simhei.ttf</c>（黑体），优先级最高。
/// </para>
/// <para>
/// 可用环境变量 <c>IQC_REPORT_FONT</c> 指定绝对路径覆盖（Linux 容器或精简系统没有中文字体时使用）。
/// </para>
/// </remarks>
public class ReportFontResolver : IFontResolver
{
    /// <summary>PDF 中使用的逻辑字体名。字体文件本身是哪个都不影响，PDF 里显示本名字。</summary>
    public const String FamilyName = "IQCReport";

    private const String RegularFace = "regular";

    private static readonly Object _lock = new();
    private static ReportFontResolver _instance;
    private static Byte[] _fontData;

    /// <summary>字体文件候选路径（按优先级）。</summary>
    private static readonly String[] _candidates =
    [
        @"C:\Windows\Fonts\simhei.ttf",
        @"C:\Windows\Fonts\simkai.ttf",
        @"C:\Windows\Fonts\simfang.ttf",
        @"C:\Windows\Fonts\Deng.ttf",
        "/usr/share/fonts/truetype/droid/DroidSansFallbackFull.ttf",
        "/usr/share/fonts/truetype/wqy/wqy-microhei.ttf",
        "/usr/share/fonts/truetype/arphic/uming.ttf",
        "/System/Library/Fonts/STHeiti Light.ttc"
    ];

    /// <summary>取得全局唯一实例（PDFsharp 的 <c>GlobalFontSettings.FontResolver</c> 是全局单例）。</summary>
    /// <returns>字体解析器实例。</returns>
    /// <exception cref="IqcBusinessException">系统里找不到可用的中文 TTF 字体。</exception>
    public static ReportFontResolver Instance
    {
        get
        {
            if (_instance != null) return _instance;

            lock (_lock)
            {
                if (_instance != null) return _instance;

                var path = ResolveFontPath();
                if (path == null)
                    throw new IqcBusinessException("服务端未找到可用的中文字体（TTF），无法生成 PDF 报告。请安装黑体（simhei.ttf）或用环境变量 IQC_REPORT_FONT 指定字体文件绝对路径。");

                _fontData = File.ReadAllBytes(path);
                return _instance = new ReportFontResolver();
            }
        }
    }

    /// <summary>本次实际使用的字体文件路径（用于日志排查）。</summary>
    public static String ResolvedFontPath { get; private set; }

    /// <summary>查找可用字体文件。</summary>
    /// <returns>字体文件绝对路径；未找到返回 null。</returns>
    public static String ResolveFontPath()
    {
        var custom = Environment.GetEnvironmentVariable("IQC_REPORT_FONT");
        if (!String.IsNullOrWhiteSpace(custom) && File.Exists(custom))
        {
            ResolvedFontPath = custom;
            return custom;
        }

        foreach (var path in _candidates)
        {
            // 明确跳过 TTC：集合字体在 PDFsharp 下不可靠
            if (!path.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)) continue;
            if (!File.Exists(path)) continue;

            ResolvedFontPath = path;
            return path;
        }

        return null;
    }

    /// <summary>把解析器注册给 PDFsharp（重复调用安全）。</summary>
    public static void Register()
    {
        var resolver = Instance;
        if (GlobalFontSettings.FontResolver == null) GlobalFontSettings.FontResolver = resolver;
    }

    /// <summary>按 faceName 返回字体字节流。</summary>
    /// <param name="faceName">face 名（本实现只有一个 regular）。</param>
    /// <returns>字体文件字节。</returns>
    public Byte[] GetFont(String faceName)
    {
        // 单字体实现：无论请求 regular 还是 bold 都返回同一份字节。
        // PDFsharp 在不同 face 名上不会伪造粗体，报告里用字号与底色区分层级即可。
        return _fontData;
    }

    /// <summary>解析字体族：恒返回唯一 face。</summary>
    /// <param name="familyName">请求的字体族名。</param>
    /// <param name="isBold">是否粗体。</param>
    /// <param name="isItalic">是否斜体。</param>
    /// <returns>字体解析信息。</returns>
    public FontResolverInfo ResolveTypeface(String familyName, Boolean isBold, Boolean isItalic)
        => new(RegularFace, isBold, isItalic);
}
