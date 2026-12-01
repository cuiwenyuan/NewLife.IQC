using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using NewLife.IQC.Entities;
using XCode;
using Xunit;

namespace NewLife.IQC.Tests;

/// <summary>
/// 实体生成链路守卫测试：锁定「生成物落点 + 生成器版本」两件事不被回退。
/// </summary>
/// <remarks>
/// 背景（2026-12-01）：生成目录原先外置为解决方案层的 <c>Entities/</c>（后改名 <c>EntityModel/</c>），
/// 与实体工程 <c>NewLife.IQC.Entities/</c> 平级并列，纯属沿袭 XCode 模板、没有任何功能收益，
/// 却要手写 <c>&lt;Compile Include&gt;</c> 外链、并逼着人 cd 到非工程目录去跑生成器。
/// 已归并回工程根目录，生成物与手写区靠命名区分。
///
/// 另一件事是生成器版本：曾实测 xcodetool <c>11.25.2026.1201</c> 会把全部实体改写
/// （<c>Convert.ToString(value)</c> → <c>value?.ToString() ?? ""</c>、每文件加 <c>#nullable disable</c>、
/// <c>Meta.Interceptors</c> → <c>Meta.Filters</c>），约 50 文件 1300 行。若工具版本不被钉死，
/// 这类漂移会静默混进业务提交。故由仓库内 <c>.config/dotnet-tools.json</c> 锁定版本。
/// <para>注：上述改写中的 <c>Convert.ToString(value)</c> → <c>value?.ToString() ?? ""</c> 属等价改写——
/// <c>Convert.ToString(Object)</c> 对 null 本来就返回 <c>String.Empty</c>，并非行为变化。
/// 早期文档曾误记为「SetItem 空值语义由 null 变空串」，已于 2026-12-01 订正。</para>
/// </remarks>
public class EntityGenerationLayoutTests
{
    private static String _slnDir;

    // 定位解决方案目录（含 NewLife.IQC.sln）。优先从测试输出目录向上找；找不到再按本文件编译期路径回退
    // ——用 dotnet build -o <临时目录> 绕开 bin 锁时，输出目录在仓库外，向上找会一路走到盘符根。
    // 与 ConfigSwitchTests.FindWebDir 同一套路，改动请同步。
    private static String SolutionDir() => _slnDir ??= FindSolutionDir();

    private static String FindSolutionDir([CallerFilePath] String sourceFile = null)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "NewLife.IQC.sln"))) return dir.FullName;
        }

        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, ".."));
    }

    private static String EntityProjectDir() => Path.Combine(SolutionDir(), "NewLife.IQC.Entities");

    /// <summary>取全部业务实体类型（[BindTable] 且实现 IEntity）。</summary>
    private static Type[] EntityTypes() => typeof(InspectionOrder).Assembly.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && typeof(IEntity).IsAssignableFrom(t))
        .OrderBy(t => t.Name)
        .ToArray();

    [Fact(DisplayName = "数据模型单一事实源须位于实体工程根目录")]
    public void ModelXml_LivesAtEntityProjectRoot()
    {
        var model = Path.Combine(EntityProjectDir(), "Model.xml");
        Assert.True(File.Exists(model), $"数据模型单一事实源缺失：{model}（应在实体工程根目录，不在解决方案层）");

        // 生成物必须与 Model.xml 同级：生成器把 .cs 写到 Model.xml 所在目录，目录一分家就得配 Link
        var csproj = Path.Combine(EntityProjectDir(), "NewLife.IQC.Entities.csproj");
        Assert.True(File.Exists(csproj), $"实体工程文件缺失：{csproj}");
    }

    [Fact(DisplayName = "生成目录不得再外置到解决方案层（EntityModel / Entities 均不得存在）")]
    public void NoGeneratedDirectory_OutsideEntityProject()
    {
        foreach (var stale in new[] { "EntityModel", "Entities" })
        {
            var dir = Path.Combine(SolutionDir(), stale);
            Assert.False(Directory.Exists(dir),
                $"解决方案层不应再出现生成目录 {stale}/（{dir}）。生成物统一落在 NewLife.IQC.Entities/，不需要 <Compile Include> 外链。");
        }
    }

    [Fact(DisplayName = "每个实体的生成文件须在实体工程根目录")]
    public void EveryEntity_HasGeneratedFileAtProjectRoot()
    {
        var dir = EntityProjectDir();
        var missing = EntityTypes()
            .Where(t => !File.Exists(Path.Combine(dir, t.Name + ".cs")))
            .Select(t => t.Name)
            .ToArray();

        Assert.True(missing.Length == 0,
            $"以下实体缺少同目录生成文件（生成器没跑或落点不对）：{String.Join("、", missing)}");
    }

    [Fact(DisplayName = "生成物不得手写：.cs 与 .Biz.cs 均须存在且同名配对")]
    public void EveryEntity_HasBizPartial()
    {
        var dir = EntityProjectDir();
        var missing = EntityTypes()
            .Where(t => !File.Exists(Path.Combine(dir, t.Name + ".Biz.cs")))
            .Select(t => t.Name)
            .ToArray();

        Assert.True(missing.Length == 0,
            $"以下实体缺少 .Biz.cs 分部（生成不完整）：{String.Join("、", missing)}");
    }

    [Fact(DisplayName = "生成器版本须由仓库内工具清单钉死（禁止依赖全局工具）")]
    public void ToolManifest_PinsXcodeTool()
    {
        // 仓库根 = 解决方案目录的上两级（src/NewLife.IQC -> src -> 仓库根）
        var repoRoot = Path.GetFullPath(Path.Combine(SolutionDir(), "..", ".."));
        var manifest = Path.Combine(repoRoot, ".config", "dotnet-tools.json");

        Assert.True(File.Exists(manifest),
            $"缺少工具清单 {manifest}。没有它，各机器的全局 xcodetool 版本不同会把实体生成出不同结果。" +
            "修复：dotnet new tool-manifest && dotnet tool install xcodetool --version <当前生成物的产出者版本>");

        using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
        Assert.True(doc.RootElement.TryGetProperty("tools", out var tools), "工具清单缺少 tools 节点");
        Assert.True(tools.TryGetProperty("xcodetool", out var tool), "工具清单未钉死 xcodetool");

        var version = tool.GetProperty("version").GetString();
        Assert.False(String.IsNullOrWhiteSpace(version), "xcodetool 版本号为空");

        // rollForward=false 才真正锁死；为 true 时 .NET 会自动往上找新版本，等于没钉
        var rollForward = tool.TryGetProperty("rollForward", out var rf) ? rf.GetBoolean() : true;
        Assert.False(rollForward, "xcodetool 的 rollForward 必须为 false，否则会静默漂到新版本");
    }
}
