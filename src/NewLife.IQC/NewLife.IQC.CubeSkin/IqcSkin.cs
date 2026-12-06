using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using NewLife.Cube;
using NewLife.Cube.Extensions;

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
    public IFileProvider CreateFileProvider() => new CubeEmbeddedFileProvider(typeof(IqcSkin).Assembly, IqcSkinService.ResourcePrefix);
}
