using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NewLife.Cube.Extensions;
using NewLife.IQC.CubeSkin;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 皮肤嵌入资源命名守卫。
/// </summary>
/// <remarks>
/// 皮肤前端产物以 <c>EmbeddedResource</c> 嵌入 <c>NewLife.IQC.CubeSkin.dll</c>，运行时由魔方的
/// <c>CubeEmbeddedFileProvider</c> 按「点号分层」把请求路径映射到资源名。因此资源名里**不允许出现斜杠**，
/// 否则 <c>index.html</c> 能正常返回、但 <c>/assets/*</c> 全部 404 —— 浏览器表现为白屏。
///
/// 这条坑在 2026-12-07 线上真实发生：csproj 只替换了 Windows 的反斜杠
/// （<c>%(RecursiveDir).Replace('\','.')</c>），GitHub Actions 的 ubuntu runner 上
/// <c>%(RecursiveDir)</c> 是正斜杠，CI 产出的资源名带 <c>/</c>，本地（Windows）构建却看不出问题。
/// 所以必须在 CI 也会跑的测试里锁死，而不是靠「本地试一下没问题」。
/// </remarks>
public class SkinResourceTests
{
    private const String _prefix = IqcSkinService.ResourcePrefix;

    /// <summary>嵌入资源必须存在且用点号分层（不含 '/' 和 '\'）。</summary>
    [Fact]
    public void EmbeddedResources_UseDotSeparators()
    {
        var names = typeof(IqcSkinService).Assembly
            .GetManifestResourceNames()
            .Where(e => e.StartsWith(_prefix, StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(names);

        // 任何斜杠都意味着 CubeEmbeddedFileProvider 找不到文件（白屏 / assets 404）
        var bad = names.Where(e => e.Contains('/') || e.Contains('\\')).ToArray();
        Assert.True(bad.Length == 0,
            "以下嵌入资源名含路径分隔符，运行时 /assets/* 会全部 404：" + Environment.NewLine +
            String.Join(Environment.NewLine, bad.Take(10)));
    }

    /// <summary>入口与静态资源都要在：index.html 由皮肤直出，assets 下是 JS/CSS chunk。</summary>
    [Fact]
    public void EmbeddedResources_ContainEntryAndAssets()
    {
        var names = typeof(IqcSkinService).Assembly.GetManifestResourceNames();

        Assert.Contains(_prefix + ".index.html", names);
        Assert.Contains(names, e => e.StartsWith(_prefix + ".assets.", StringComparison.Ordinal) && e.EndsWith(".js", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names, e => e.StartsWith(_prefix + ".assets.", StringComparison.Ordinal) && e.EndsWith(".css", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>模拟浏览器：读取 index.html 里引用的 /assets/* 资源，逐个交给魔方的文件提供者解析。</summary>
    /// <remarks>
    /// 前两项断言资源名格式，这一项断言魔方的映射逻辑真的能把它解析出来 —— 只有都通过，
    /// 部署后才不会出现「index.html 出来了、控制台一片 404」。
    /// 注意 <c>CubeEmbeddedFileProvider</c> 不支持目录枚举（任何路径 GetDirectoryContents 都是 NotFound），
    /// 所以只能从 index.html 里取真实引用路径，这也正是浏览器实际请求的路径。
    /// </remarks>
    [Fact]
    public void FileProvider_ResolvesAssetsReferencedByIndexHtml()
    {
        var asm = typeof(IqcSkinService).Assembly;
        var provider = new CubeEmbeddedFileProvider(asm, _prefix);

        // 首页：RecursiveDir 为空，任何构建方式都正常 —— 线上正是这一半正常，才让问题看起来像白屏
        Assert.True(provider.GetFileInfo("/index.html").Exists, "首页 index.html 未命中");

        using var stream = asm.GetManifestResourceStream(_prefix + ".index.html");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        var html = reader.ReadToEnd();

        var refs = Regex.Matches(html, "[\"'](/assets/[^\"']+)[\"']")
            .Select(e => e.Groups[1].Value)
            .Distinct()
            .ToArray();

        Assert.NotEmpty(refs);

        // CI 上资源名带 '/' 时，这里每一个都会 exists=false，即线上 /assets/* 全 404
        var missing = refs.Where(e => !provider.GetFileInfo(e).Exists).ToArray();
        Assert.True(missing.Length == 0,
            "index.html 引用的以下资源解析不到，浏览器会白屏（/assets/* 404）：" + Environment.NewLine +
            String.Join(Environment.NewLine, missing.Take(10)));
    }
}
