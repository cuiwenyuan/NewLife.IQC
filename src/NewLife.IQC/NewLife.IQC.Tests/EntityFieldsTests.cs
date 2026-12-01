using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NewLife.IQC.Entities;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 字段句柄守卫：锁住「拼查询条件只发生在实体程序集内」这件事。
/// </summary>
/// <remarks>
/// 背景（2026-12-01）：XCode 12.4 新增分析器 <c>XC0001</c>，判定 <c>Entity._.Field</c> 属于数据层句柄、
/// 只能在实体程序集内使用，应用层应改调实体查询方法。据此把条件组装分成两层：
/// <list type="bullet">
/// <item><c>Entities/Queries/EntityQueries.cs</c> 的 <c>Finder</c> —— Services / Web 的查询入口；</item>
/// <item><c>Entities/Fields/EntityFields.cs</c> 的 <c>Col</c> —— 只给单元测试断言用。</item>
/// </list>
///
/// 本测试守三件事：① 每个 <c>Col</c> 别名都真实对应一个同名字段（防 Model.xml 删字段后残留悬空别名）；
/// ② 应用层不出现 <c>实体._.字段</c> 直连；③ Services / Web 不出现 <c>实体.Col.字段</c>
/// （<c>Col</c> 已降级为测试专用，生产代码一律走 <c>Finder</c>）。
/// 这三条加上分析器本身，构成多重保险，因此仓库根不需要 <c>.editorconfig</c> 的 XC0001 抑制。
/// </remarks>
public class EntityFieldsTests
{
    /// <summary>已登记的别名字段总数。测试需要新字段时此数随之调整（与表数量断言同一维护口径）。</summary>
    private const Int32 ExpectedFieldCount = 13;

    private static String _slnDir;

    // 定位解决方案目录（含 NewLife.IQC.sln）。与 EntityGenerationLayoutTests / ConfigSwitchTests 同一套路，改动请同步。
    private static String SolutionDir() => _slnDir ??= FindSolutionDir();

    private static String FindSolutionDir([CallerFilePath] String sourceFile = null)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "NewLife.IQC.sln"))) return dir.FullName;
        }

        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, ".."));
    }

    /// <summary>取全部带 <c>Col</c> 别名的实体类型。</summary>
    private static IEnumerable<(Type Entity, Type Col)> ColTypes() => typeof(InspectionOrder).Assembly
        .GetTypes()
        .Select(t => (Entity: t, Col: t.GetNestedType("Col", BindingFlags.Public)))
        .Where(e => e.Col != null)
        .OrderBy(e => e.Entity.Name, StringComparer.Ordinal);

    /// <summary>取程序集内全部实体类型名（判定口径与 XC0001 分析器一致：实现 XCode.IEntity）。</summary>
    /// <remarks>不能用 <see cref="ColTypes"/> 代替：别名清单是按需裁剪的，
    /// 未登记别名的实体（如 SysParam）同样要纳入直连扫描，否则守卫会漏。</remarks>
    private static String[] EntityNames() => typeof(InspectionOrder).Assembly
        .GetTypes()
        .Where(t => t.GetInterfaces().Any(i => i.Name == "IEntity" && i.Namespace == "XCode"))
        .Select(t => t.Name)
        .OrderBy(e => e, StringComparer.Ordinal)
        .ToArray();

    /// <summary>在指定工程的源码里按正则扫描，返回命中行。</summary>
    private static List<String> Scan(String[] projects, Regex pattern)
    {
        var root = SolutionDir();
        var hits = new List<String>();

        foreach (var proj in projects)
        {
            var dir = Path.Combine(root, proj);
            if (!Directory.Exists(dir)) continue;

            foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                var sep = Path.DirectorySeparatorChar;
                if (file.Contains($"{sep}bin{sep}") || file.Contains($"{sep}obj{sep}")) continue;

                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    if (pattern.IsMatch(lines[i]))
                        hits.Add($"{Path.GetFileName(file)}:{i + 1}  {lines[i].Trim()}");
                }
            }
        }

        return hits;
    }

    [Fact(DisplayName = "字段句柄：每个别名都对得上实体字段")]
    public void Col_AliasesMatchEntityFields()
    {
        var total = 0;
        var problems = new List<String>();

        foreach (var (entity, col) in ColTypes())
        {
            var fields = col.GetProperties(BindingFlags.Public | BindingFlags.Static);
            if (fields.Length == 0) problems.Add($"{entity.Name}.Col 存在但没有任何属性");

            foreach (var p in fields)
            {
                total++;

                // 语义等价的前提：别名必须就是 XCode 的 Field，不能偷偷换成字符串
                if (p.PropertyType.Name != "Field")
                    problems.Add($"{entity.Name}.Col.{p.Name} 的类型是 {p.PropertyType.Name}，应为 Field");

                var value = p.GetValue(null);
                if (value == null)
                {
                    problems.Add($"{entity.Name}.Col.{p.Name} 取值为 null（字段可能已从 Model.xml 删除）");
                    continue;
                }

                // Field.Name 与属性名必须一致，否则别名会悄悄指向另一个字段
                var nameProp = value.GetType().GetProperty("Name");
                var fieldName = nameProp?.GetValue(value) as String;
                if (!String.Equals(fieldName, p.Name, StringComparison.Ordinal))
                    problems.Add($"{entity.Name}.Col.{p.Name} 实际指向字段「{fieldName}」，与属性名不一致");
            }
        }

        Assert.True(problems.Count == 0, "字段别名与实体字段不一致：" + Environment.NewLine + String.Join(Environment.NewLine, problems));
        Assert.Equal(ExpectedFieldCount, total);
    }

    [Fact(DisplayName = "字段句柄：应用层不得直接使用 Entity._.Field")]
    public void NoFieldHandleOutsideEntityAssembly()
    {
        // 只认已知业务实体名，避免把注释里的示例文字（如「Entity._.Field」）误判
        var pattern = new Regex(@"\b(" + String.Join("|", EntityNames()) + @")\._\.");

        var offenders = Scan(["NewLife.IQC.Services", "NewLife.IQC.Tests", "NewLife.IQC.Web"], pattern);

        Assert.True(offenders.Count == 0,
            "应用层仍在直接使用字段句柄，Services/Web 请改为 `实体.Finder.方法`，测试请改为 `实体.Col.字段`：" +
            Environment.NewLine + String.Join(Environment.NewLine, offenders));
    }

    [Fact(DisplayName = "字段句柄：Services 与 Web 不得使用 Col 别名")]
    public void AppLayerMustNotUseColAliases()
    {
        // Col 已降级为「测试专用的断言句柄」。生产代码绕开 Finder 直接拼条件，等于把 XC0001
        // 想挡的东西从后门放回来，所以这里用源码扫描钉死。
        var pattern = new Regex(@"\b(" + String.Join("|", EntityNames()) + @")\.Col\.");

        var offenders = Scan(["NewLife.IQC.Services", "NewLife.IQC.Web"], pattern);

        Assert.True(offenders.Count == 0,
            "Services/Web 不得使用 Col 别名，请改用 `实体.Finder.方法`（条件组装收在实体程序集内）：" +
            Environment.NewLine + String.Join(Environment.NewLine, offenders));
    }
}
