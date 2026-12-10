using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 注释守卫：Services 里「会抛 <see cref="IqcBusinessException"/> 的公开方法」必须写明抛出条件（《22》M3）。
/// </summary>
/// <remarks>
/// <para>背景：2026-12-09 审计发现 77 处 <c>throw new IqcBusinessException</c> 只对应 19 条<b>具体</b>注释，
/// 另有 17 条是同类型的套话副本（<c>参数或状态不满足业务规则时抛出</c>）——写了等于没写，还让 XML 文档里
/// 同一异常类型出现两次。</para>
/// <para>本守卫只管「有没有」，不管「写得好不好」：要求抛出方法的上方注释块里出现
/// <c>&lt;exception cref="IqcBusinessException"&gt;</c>。文案质量属于 code review，机器判不了。
/// 顺便也拦住了套话副本——套话同样满足「有」，但清理之后再加一条就没意义了，故在文案里明确要求写清条件。</para>
/// </remarks>
public class XmlDocCoverageTests
{
    private static String _slnDir;

    // 定位解决方案目录（含 NewLife.IQC.sln）。与 EntityFieldsTests / OpsControllerThinnessTests 同一套路。
    private static String SolutionDir() => _slnDir ??= FindSolutionDir();

    private static String FindSolutionDir([System.Runtime.CompilerServices.CallerFilePath] String sourceFile = null)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "NewLife.IQC.sln"))) return dir.FullName;
        }

        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile) ?? Directory.GetCurrentDirectory(), ".."));
    }

    [Fact(DisplayName = "注释：抛 IqcBusinessException 的公开方法必须写明抛出条件")]
    public void ThrowingMethodsMustDocumentException()
    {
        var dir = Path.Combine(SolutionDir(), "NewLife.IQC.Services");
        Assert.True(Directory.Exists(dir), $"找不到 Services 工程目录 {dir}");

        var missing = new List<String>();
        var boilerplate = new List<String>();
        const String filler = "参数或状态不满足业务规则时抛出";

        foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
        {
            var sep = Path.DirectorySeparatorChar;
            if (file.Contains($"{sep}obj{sep}") || file.Contains($"{sep}bin{sep}")) continue;

            var lines = File.ReadAllLines(file);
            var pending = new List<String>();
            String current = null;
            var documented = true;

            for (var i = 0; i < lines.Length; i++)
            {
                var text = lines[i];
                var trimmed = text.TrimStart();

                if (trimmed.StartsWith("///", StringComparison.Ordinal))
                {
                    pending.Add(trimmed);
                    continue;
                }

                // 公开方法声明（构造器与常量不会匹配：必须带返回类型）
                // 泛型方法（ReadPage&lt;T&gt;）的方法名与括号之间隔着类型参数，正则必须容忍
                var decl = Regex.Match(text, @"^\s*public\s+(?:static\s+)?[\w<>,\[\]\.\? ]+\s+(\w+)(?:<[^>]*>)?\s*\(");
                if (decl.Success && !text.Contains(" class ") && !text.Contains(" const "))
                {
                    current = decl.Groups[1].Value;
                    documented = pending.Any(e => e.Contains("<exception cref=\"IqcBusinessException\">"));
                    if (documented && pending.Any(e => e.Contains(filler)))
                        boilerplate.Add($"{Path.GetFileName(file)}:{i + 1}  {current}");
                    pending.Clear();
                    continue;
                }

                if (trimmed.Length > 0) pending.Clear();

                if (current != null && text.Contains("throw new IqcBusinessException") && !documented)
                    missing.Add($"{Path.GetFileName(file)}:{i + 1}  {current}");
            }
        }

        Assert.True(missing.Count == 0,
            "以下公开方法会抛 IqcBusinessException，但注释里没写抛出条件（调用方据此写 400 文案）：" +
            Environment.NewLine + String.Join(Environment.NewLine, missing));

        Assert.True(boilerplate.Count == 0,
            "以下方法用了套话「参数或状态不满足业务规则时抛出」，请改写成具体条件（不存在/未发布/已停用/类别错配…）：" +
            Environment.NewLine + String.Join(Environment.NewLine, boilerplate));
    }
}
