using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NewLife.IQC.Entities;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 分层守卫：Cube 自建运维页控制器不得直接读写实体（《22》D2 收口后的固化手段）。
/// </summary>
/// <remarks>
/// <para>2026-12-09 把 <c>DimensionSpecImportController</c>（368 行 / 24 处数据访问）与
/// <c>ItemMasterController</c>（198 行）的查询与写后维护下沉到 Services，控制器只剩 HTTP 与统一响应。
/// 这条守卫用来防止「下次顺手又在控制器里写一行 <c>ItemMaster.FindAll()</c>」把它重新养肥。</para>
/// <para><b>判据只认「实体静态方法的直接调用」</b>：<c>实体.Finder.方法(...)</c> 是《05》批准的查询入口，
/// 正则要求点号后紧跟方法名加圆括号，因此不会命中 Finder 通道；常量引用（<c>InspectPlan.CategoryVisual</c>）
/// 没有圆括号同样不命中。实例方法（<c>item.Update()</c>）不在本守卫范围——那类写后维护应由服务承担，
/// 靠 code review 兜底。</para>
/// </remarks>
public class OpsControllerThinnessTests
{
    private static String _slnDir;

    // 定位解决方案目录（含 NewLife.IQC.sln）。与 EntityFieldsTests / ConfigSwitchTests 同一套路，改动请同步。
    private static String SolutionDir() => _slnDir ??= FindSolutionDir();

    private static String FindSolutionDir([System.Runtime.CompilerServices.CallerFilePath] String sourceFile = null)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "NewLife.IQC.sln"))) return dir.FullName;
        }

        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile) ?? Directory.GetCurrentDirectory(), ".."));
    }

    /// <summary>取程序集内全部实体类型名（与 XC0001 分析器同口径：实现 XCode.IEntity）。</summary>
    private static String[] EntityNames() => typeof(InspectionOrder).Assembly
        .GetTypes()
        .Where(t => t.GetInterfaces().Any(i => i.Name == "IEntity" && i.Namespace == "XCode"))
        .Select(t => t.Name)
        .OrderBy(e => e, StringComparer.Ordinal)
        .ToArray();

    [Fact(DisplayName = "分层：运维页控制器不得直接调用实体静态方法")]
    public void OpsControllersMustNotQueryEntitiesDirectly()
    {
        var dir = Path.Combine(SolutionDir(), "NewLife.IQC.Web", "Areas", "Basics", "Controllers");
        Assert.True(Directory.Exists(dir), $"找不到运维页控制器目录 {dir}");

        var pattern = new Regex(@"\b(" + String.Join("|", EntityNames()) + @")\s*\.\s*\w+\s*\(", RegexOptions.Compiled);
        var hits = new System.Collections.Generic.List<String>();

        foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var text = lines[i];
                var trimmed = text.TrimStart();
                // 跳过注释行：文档里举例「控制器曾直接 ItemMaster.FindAll()」不该算违规
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal)) continue;
                if (!pattern.IsMatch(text)) continue;

                hits.Add($"{Path.GetFileName(file)}:{i + 1}  {text.Trim()}");
            }
        }

        Assert.True(hits.Count == 0,
            "运维页控制器出现了实体静态调用，请把查询/写后维护下沉到 Services（控制器只做 HTTP 与统一响应）：" +
            Environment.NewLine + String.Join(Environment.NewLine, hits));
    }
}
