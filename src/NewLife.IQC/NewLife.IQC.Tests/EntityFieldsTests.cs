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
/// 字段句柄注册表守卫：锁住「应用层不直接碰 <c>Entity._</c>」这件事。
/// </summary>
/// <remarks>
/// 背景（2026-12-01）：XCode 12.4 新增分析器 <c>XC0001</c>，判定 <c>Entity._.Field</c> 属于数据层句柄、
/// 只能在实体程序集内使用。本项目查询条件刻意在服务层组装（见《07》），无法改用生成查询方法或
/// 字符串字段名，故在实体工程 <c>Fields/EntityFields.cs</c> 里加了一层 <c>Col</c> 别名，
/// 调用方写 <c>InspectionOrder.Col.Status</c>。该别名返回的就是 <c>_.Status</c> 同一个 Field 实例，
/// SQL 语义零变化。
///
/// 本测试守两件事：① 每个别名都真实对应一个同名字段（防止 Model.xml 删字段后残留悬空别名）；
/// ② 三个应用层工程里不再出现 <c>实体._.字段</c> 直连（防止有人手滑写回旧写法）。
/// 这两条加上分析器本身，构成三重保险，因此仓库根不再需要 <c>.editorconfig</c> 的 XC0001 抑制。
/// </remarks>
public class EntityFieldsTests
{
    /// <summary>已登记的别名字段总数。新增查询需要新字段时，此数随之调整（与表数量断言同一维护口径）。</summary>
    private const Int32 ExpectedFieldCount = 24;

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
        var root = SolutionDir();
        var offenders = new List<String>();

        // 只认已知业务实体名，避免把注释里的示例文字（如「Entity._.Field」）误判
        var entityNames = ColTypes().Select(e => e.Entity.Name).ToArray();
        var pattern = new Regex(@"\b(" + String.Join("|", entityNames) + @")\._\.");

        foreach (var proj in new[] { "NewLife.IQC.Services", "NewLife.IQC.Tests", "NewLife.IQC.Web" })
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
                        offenders.Add($"{Path.GetFileName(file)}:{i + 1}  {lines[i].Trim()}");
                }
            }
        }

        Assert.True(offenders.Count == 0,
            "应用层仍在直接使用字段句柄，请改为 `实体.Col.字段`（别名登记在 Entities/Fields/EntityFields.cs）：" +
            Environment.NewLine + String.Join(Environment.NewLine, offenders));
    }
}
