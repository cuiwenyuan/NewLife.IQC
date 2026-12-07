using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using NewLife.Cube;
using NewLife.Cube.Extensions;
using NewLife.Log;

namespace NewLife.IQC.CubeSkin;

/// <summary>IQC 自建前端皮肤服务。</summary>
/// <remarks>
/// 魔方的后台前端是可替换的「皮肤」：实现 <see cref="ICubeSkin"/> 并交出前端编译产物即可接管 SPA。
/// 官方 Vue 皮肤与本项目自建皮肤按 <see cref="ICubeSkin.Name"/> 共存于发布目录；
/// <see cref="UseIqcSkin"/> 只设置强制选择，不重复注册中间件与回退路由。
/// </remarks>
public static class IqcSkinService
{
    /// <summary>皮肤标识，与配置项 <c>Iqc:SpaSkin</c> 取值一致。</summary>
    public const String SkinName = "IQC";

    /// <summary>嵌入资源名前缀，必须与 NewLife.IQC.CubeSkin.csproj 的 LogicalName 一致。</summary>
    public const String ResourcePrefix = "NewLife.IQC.CubeSkin.wwwroot";

    /// <summary>使用 IQC 自建前端皮肤。</summary>
    /// <remarks>皮肤包由 <c>UseCube</c> 自动发现，本方法仅用于强制指定，便于与官方 Vue 皮肤对照和回退。</remarks>
    /// <param name="app">应用实例。</param>
    /// <param name="env">宿主环境。</param>
    /// <returns>原应用实例，便于链式调用。</returns>
    public static WebApplication UseIqcSkin(this WebApplication app, IWebHostEnvironment env) => app.UseCubeSkin(env, SkinName);
}

/// <summary>IQC 前端皮肤。由魔方自动发现，多个皮肤包共存时可通过 <c>SpaSkin</c> 切换。</summary>
internal sealed class IqcSkin : ICubeSkin
{
    /// <summary>皮肤标识。</summary>
    public String Name => IqcSkinService.SkinName;

    /// <summary>显示名称。</summary>
    public String DisplayName => "IQC 来料检验后台";

    /// <summary>创建静态资源文件提供者。前端编译产物编译时嵌入程序集，无需物理文件。</summary>
    /// <returns>读取嵌入资源的静态文件提供者。</returns>
    public IFileProvider CreateFileProvider()
    {
        var asm = typeof(IqcSkin).Assembly;
        CheckResourceNames(asm);

        return new CubeEmbeddedFileProvider(asm, IqcSkinService.ResourcePrefix);
    }

    /// <summary>启动自检：嵌入资源名必须用点号分层。</summary>
    /// <remarks>
    /// <see cref="CubeEmbeddedFileProvider"/> 按点号分层把请求路径映射到资源名，资源名里一旦混进斜杠，
    /// 首页 <c>index.html</c> 仍能返回、但 <c>/assets/*</c> 全部 404，现场只表现为浏览器白屏，极难定位。
    /// 2026-12-07 线上已真实踩过一次（CI 产出的资源名带正斜杠）。此处把问题提前写进日志。
    /// </remarks>
    /// <param name="asm">皮肤程序集。</param>
    internal static void CheckResourceNames(Assembly asm)
    {
        var prefix = IqcSkinService.ResourcePrefix;
        var bad = asm.GetManifestResourceNames()
            .Where(e => e.StartsWith(prefix, StringComparison.Ordinal))
            .Where(e => e.Contains('/') || e.Contains('\\'))
            .Take(10)
            .ToArray();

        if (bad.Length > 0)
            XTrace.WriteLine("【皮肤】嵌入资源名含路径分隔符，前端 /assets/* 会全部 404：{0}。请检查 NewLife.IQC.CubeSkin.csproj 的 LogicalName 是否替换了两种目录分隔符。", String.Join("; ", bad));
    }
}
