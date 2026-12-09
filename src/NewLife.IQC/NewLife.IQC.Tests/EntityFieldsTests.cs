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

    [Fact(DisplayName = "查询通道：应用层不得调用生成的多行查询（会读实体缓存）")]
    public void AppLayerMustNotCallGeneratedMultiRowQueries()
    {
        // 生成器产出的 FindAllByXxx 在 Meta.Session.Count < MaxCacheCount 时会改读 Meta.Cache
        // （见 EntityQueries.cs 头部注释）。应用层拼条件的查询必须走 `实体.Finder.方法`，
        // 否则写入后立刻回读会拿到旧集合——这类缺陷只会少算/多算，不报错，最难发现。
        // 主键/单键查询（FindById、FindByCode）与无条件 FindCount() 允许直调：它们不拼业务条件。
        var hits = new List<String>();

        foreach (var entity in EntityNames())
        {
            var generated = GeneratedMultiRowMethods(entity);
            if (generated.Count == 0) continue;

            var pattern = new Regex(@"\b" + entity + @"\.(\w+)\s*\(", RegexOptions.Compiled);
            foreach (var (file, no, line) in AppLayerLines())
            {
                var match = pattern.Match(line);
                if (!match.Success) continue;

                var method = match.Groups[1].Value;
                if (!generated.Contains(method)) continue;

                hits.Add($"{file}:{no}  {line.Trim()}");
            }
        }

        Assert.True(hits.Count == 0,
            "应用层调用了生成的多行查询（读实体缓存），请改为 `实体.Finder.同方法`：" +
            Environment.NewLine + String.Join(Environment.NewLine, hits));
    }

    /// <summary>取生成文件 <c>{Entity}.cs</c> 中声明的「多行/带条件」查询方法名。</summary>
    /// <remarks>只看根目录的生成文件：<c>{Entity}.Biz.cs</c> 是生成器不覆盖的业务扩展区，里面手写的方法直查库，不算违规。</remarks>
    private static HashSet<String> GeneratedMultiRowMethods(String entity)
    {
        var file = Path.Combine(SolutionDir(), "NewLife.IQC.Entities", entity + ".cs");
        var result = new HashSet<String>(StringComparer.Ordinal);
        if (!File.Exists(file)) return result;

        var pattern = new Regex(@"public static\s+[\w<>,\[\]\. ]+\s+(\w+)\s*\(", RegexOptions.Compiled);
        foreach (var line in File.ReadAllLines(file))
        {
            var match = pattern.Match(line);
            if (!match.Success) continue;

            var name = match.Groups[1].Value;
            if (name.StartsWith("FindAllBy", StringComparison.Ordinal)) result.Add(name);
            else if (name.StartsWith("FindCount", StringComparison.Ordinal) && !line.Contains("()")) result.Add(name);
        }

        return result;
    }

    /// <summary>枚举 Services / Web 的源码行（跳过注释，避免把文档里的示例调用当成代码）。</summary>
    private static IEnumerable<(String File, Int32 LineNo, String Text)> AppLayerLines()
    {
        foreach (var proj in new[] { "NewLife.IQC.Services", "NewLife.IQC.Web" })
        {
            var dir = Path.Combine(SolutionDir(), proj);
            if (!Directory.Exists(dir)) continue;

            var sep = Path.DirectorySeparatorChar;
            foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{sep}bin{sep}") || file.Contains($"{sep}obj{sep}")) continue;

                var lines = File.ReadAllLines(file);
                var name = Path.GetFileName(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var text = lines[i];
                    var trimmed = text.TrimStart();
                    if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal)) continue;

                    yield return (name, i + 1, text);
                }
            }
        }
    }

    [Fact(DisplayName = "测试库：TestDb 的连接名清单覆盖全部实体")]
    public void TestDbCoversAllEntities()
    {
        // TestDb.NewDb() 必须给每个实体改 Table/Meta 连接名；漏一个就会偶发命中旧库空表。
        // XCode 12.4 的 Meta 成员无法反射稳定获取（试过，全量测试直接崩），
        // 因此用源码扫描守住「清单与实体集合一致」，新增实体忘了补行会在这里报出来。
        var path = Path.Combine(SolutionDir(), "NewLife.IQC.Tests", "TestDb.cs");
        Assert.True(File.Exists(path), $"找不到 {path}");

        var text = File.ReadAllText(path);
        var missing = EntityNames()
            .Where(name => !text.Contains($"{name}.Meta.Table.ConnName", StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0,
            "TestDb.NewDb() 未覆盖以下实体（新增实体请在清单里补一行）：" + String.Join("、", missing));
    }
}
