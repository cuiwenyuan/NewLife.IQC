using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NewLife.Cube;
using NewLife.IQC.CubeSkin;
using NewLife.IQC.Services;
using NewLife.IQC.Services.Integration;
using NewLife.IQC.Web.Background;
using NewLife.IQC.Web.Database;
using NewLife.IQC.Web.Filters;
using NewLife.IQC.Web.Security;
using NewLife.IQC.Web.Services;
using NewLife.Log;
using XCode.DataAccessLayer;

// 来料检验追踪系统（NewLife.IQC）Web 入口
// 后端：ASP.NET Core + NewLife.Cube（魔方后台）+ XCode（ORM）
// 前端：Vue3 + Element Plus（前后端分离，前端工程独立于本仓库）
var builder = WebApplication.CreateBuilder(args);

// 初始化 NewLife 日志门面，并向 DI 注册 ILog（Cube 内部服务 CubeFileStorage 等依赖）。
XTrace.UseConsole();
builder.Services.AddSingleton<ILog>(XTrace.Log);

// 数据库默认 SQL Server：appsettings.json 与各环境配置均为 Initial Catalog=IQC + Windows 集成认证。
// 可用环境变量 ConnectionStrings__Default 覆盖（如临时切 SQLite 联调）；NewLife:Data:Default 同步双写以兼容 XCode 原生配置读取。
// 开发环境预建 App_Data 目录：不再用于 SQLite 落盘，而是缺陷照片上传目录（DefectPhotoController）。
var environmentName = builder.Environment.EnvironmentName;
if (environmentName == "Development" || environmentName == "Test")
{
    Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, "App_Data"));
}

// XCode 的 DbFactory.GetProviderType 在连接串未带 provider 参数时默认推断为 SQLite，
// 因此必须显式传第 4 个参数，让驱动类型与连接串一致（生产恒为 SqlServer）。
// AddConnStr 会覆盖同名连接并重置已建 DAL 实例，必须在 UseCube 初始化实体之前调用。
// 这一步是「默认 MSSQL」真正生效的关键；仅改 appsettings 不会改变 XCode 实际使用的驱动类型。
//
// 2026-12-09：驱动名改为可配置（Iqc:DbProvider，默认 SqlServer），供 HTTP 层冒烟测试用临时 SQLite
// 起真实宿主——不改这一处，进程内测试无法绕过对本机 SQL Server 的依赖（E2E 审计缺口）。
// 2026-12-21：连接串改到 Build() 之后从 app.Configuration 读取——WebApplicationFactory 的
// ConfigureAppConfiguration 在 Build() 阶段才合并，顶层提前读 builder.Configuration 看不到测试注入的
// SQLite 覆盖，CI（无 SQL Server）会在 UseCube 初始化实体时直接连库失败。


// 注册 MVC 控制器与视图（NewLife.Cube 基于 MVC，UseCube 内部 MapControllerRoute 依赖此服务，须在 AddCube 之前）
// 同时挂载 API 统一异常过滤器：仅处理 /api/ 路径，把 IqcBusinessException 映射为 400，其余异常收敛为 500。
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<ApiExceptionFilter>();
});

// 外部系统接口认证配置（Iqc:ExternalApi）：appId + Token + IP 白名单，独立于 Cube 会话认证。
builder.Services.Configure<NewLife.IQC.Web.Security.ExternalApiOptions>(
    builder.Configuration.GetSection(NewLife.IQC.Web.Security.ExternalApiOptions.SectionName));

// 对接配置（拉取模式：IQC 主动调 ERP/OA 的接口取数据）。
// 推送模式（ERP/OA 调本系统的 API-00/02/03/05）不受本配置影响。
// 默认 Enabled=false：只保留手动触发（/api/sync/*、/api/integrations/*），定时任务不跑。
// 未配置 BaseUrl 时手动触发会明确提示「未配置」，不会静默返回 0 条。
builder.Services.Configure<ReceiptSyncOptions>(builder.Configuration.GetSection(ReceiptSyncOptions.SectionName));
builder.Services.Configure<MasterDataPullOptions>(builder.Configuration.GetSection(MasterDataPullOptions.SectionName));

// 文件日志归档：默认关闭；启用时需显式列出日志目录，不替用户猜生产路径。
builder.Services.Configure<LogArchiveOptions>(builder.Configuration.GetSection(LogArchiveOptions.SectionName));

// 报告发送渠道（B3 留的扩展点）：默认只有 Screen；配置了 Iqc:Smtp 才多一个 Email 渠道。
// 渠道未启用时不是"不注册"，而是注册后在 Dispatch 里给出明确失败说明，前端能看到原因。
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.AddSingleton<IReportChannel>(sp =>
    new SmtpReportChannel(sp.GetRequiredService<IOptionsMonitor<SmtpOptions>>().CurrentValue));
builder.Services.AddScoped<ReportSendService>(sp => new ReportSendService(sp.GetServices<IReportChannel>()));

// 反向代理后的真实客户端 IP：A1 外部接口白名单与实体审计 IP 都读 HttpContext.Connection.RemoteIpAddress。
// 默认关闭（直连部署不需要）；反代部署必须显式开启并列出受信任代理 IP，
// 否则白名单会拿到代理地址，且直接信任 X-Forwarded-For 会被伪造绕过。
var forwardedSection = builder.Configuration.GetSection("Iqc:ForwardedHeaders");
var useForwardedHeaders = forwardedSection.GetValue<Boolean>("Enabled");
if (useForwardedHeaders)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        foreach (var text in forwardedSection.GetSection("KnownProxies").Get<String[]>() ?? [])
        {
            if (IPAddress.TryParse(text?.Trim(), out var proxy)) options.KnownProxies.Add(proxy);
        }
    });
}

// 调用上游用的是 HttpClient（方向与外部接口相反：本系统出示 X-IQC-AppId/Token，由上游校验）。

// CORS（2026-12-04）：支持前端独立部署（IIS 静态站点免 URL Rewrite/ARR 反代）——
// 前端 public/config.js 的 apiBase 指向后端地址，浏览器跨域直连。
// 配置 Cors:AllowedOrigins 数组：空/缺省 = 不启用（同域部署现状，零行为变化）；
// 含 "*" = 放行任意来源（内网调试用）；生产建议显式列出前端站点地址。
// AllowCredentials 必须：前端 withCredentials=true，MVC 会话模式靠 Cookie。
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<String[]>() ?? [];
if (corsOrigins.Length > 0)
{
    builder.Services.AddCors(options => options.AddPolicy("IqcFrontend", policy =>
    {
        if (corsOrigins.Contains("*"))
            policy.SetIsOriginAllowed(_ => true);
        else
            policy.WithOrigins(corsOrigins);
        policy.AllowAnyHeader().AllowAnyMethod().AllowCredentials();
    }));
}
builder.Services.AddHttpClient("iqc-receipt-pull", (sp, client) =>
{
    var o = sp.GetRequiredService<IOptionsMonitor<ReceiptSyncOptions>>().CurrentValue;
    client.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds > 0 ? o.TimeoutSeconds : 30);
});
builder.Services.AddHttpClient("iqc-master-pull", (sp, client) =>
{
    var o = sp.GetRequiredService<IOptionsMonitor<MasterDataPullOptions>>().CurrentValue;
    client.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds > 0 ? o.TimeoutSeconds : 30);
});

// 同步服务：适配层在此选择实现，业务编排只依赖接口。
// 换中间库直读或 MQ 时，只改这几处注册，ReceiptSyncService / MasterDataPullService 不动。
builder.Services.AddScoped<IReceiptSource>(sp => new RestReceiptSource(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("iqc-receipt-pull"),
    sp.GetRequiredService<IOptionsMonitor<ReceiptSyncOptions>>().CurrentValue));
builder.Services.AddScoped<ReceiptSyncService>(sp => new ReceiptSyncService(
    sp.GetRequiredService<IReceiptSource>(),
    sp.GetRequiredService<IOptionsMonitor<ReceiptSyncOptions>>().CurrentValue));
builder.Services.AddScoped<ISupplierPullSource>(sp => new RestSupplierSource(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("iqc-master-pull"),
    sp.GetRequiredService<IOptionsMonitor<MasterDataPullOptions>>().CurrentValue));
builder.Services.AddScoped<IItemMasterPullSource>(sp => new RestItemMasterSource(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("iqc-master-pull"),
    sp.GetRequiredService<IOptionsMonitor<MasterDataPullOptions>>().CurrentValue));
builder.Services.AddScoped<MasterDataPullService>(sp => new MasterDataPullService(
    sp.GetRequiredService<ISupplierPullSource>(),
    sp.GetRequiredService<IItemMasterPullSource>(),
    sp.GetRequiredService<IOptionsMonitor<MasterDataPullOptions>>().CurrentValue));

// 定时任务：两条链路各自一个循环与间隔，配置未启用时每分钟只看一眼配置（不碰数据库）。
builder.Services.AddHostedService<ErpReceiptPullWorker>();
builder.Services.AddHostedService<ErpMasterDataPullWorker>();
builder.Services.AddHostedService<LogArchiveWorker>();
// 启动后幂等登记 IQC 业务权限资源菜单（隐藏），供 Cube「角色管理」授权；失败不阻止启动
builder.Services.AddHostedService<IqcPermissionMenuHostedService>();

// 注册 Cube 魔方后台与 XCode 数据层（自动为所有 Entity<T> 实体生成管理界面）
builder.Services.AddCube();

// 注册 ITracer：AddCube 内部通过 StarFactory.Tracer 注册了 ITracer，但本机未接入星尘(Star)服务，
// 该 Tracer 为 null；UseStardust 用 GetRequiredService<ITracer>() 取到 null 会被 MS DI 判定为“未注册”而抛异常。
// 因此在 AddCube 之后用非 null 的 new DefaultTracer() 注册 ITracer（后注册者优先），确保解析到真实实例。
// 注意：DefaultTracer.Instance 在未接入 Star 时为 null，故必须用 new DefaultTracer() 显式构造。
builder.Services.AddSingleton<ITracer>(new DefaultTracer());

// 当前用户解析（业务 API 与魔方宿主形态之间的唯一接缝）。
// 业务控制器只依赖 ICurrentUserProvider，不直接引用 NewLife.Cube 类型：
//   · 魔方切 WebAPI 版（令牌 Bearer）还是 MVC 版（会话 Cookie），业务层零改动；
//   · 两者底层 ManagerProviderHelper.TryLogin 会自动适配各自的用户态载体，故一个实现即可覆盖。
//   · 将来换掉魔方或改认证机制，只需替换实现类，控制器不动。
builder.Services.AddSingleton<ICurrentUserProvider, CubeCurrentUserProvider>();

var app = builder.Build();

// XCode 连接串必须在 UseCube 初始化实体之前注册，但要等 Build() 合并完 WebApplicationFactory
// 注入的配置后再读（见文件上方 2026-12-21 说明）。
var dbProvider = app.Configuration["Iqc:DbProvider"];
if (String.IsNullOrWhiteSpace(dbProvider)) dbProvider = "SqlServer";

var defaultConnectionString = app.Configuration.GetConnectionString("Default");
if (String.IsNullOrWhiteSpace(defaultConnectionString))
    throw new InvalidOperationException("缺少 ConnectionStrings:Default 配置，无法启动 IQC");
DAL.AddConnStr("Default", defaultConnectionString, null, dbProvider);
// Cube 系统库同样显式指定驱动：Membership（用户/角色/菜单/令牌）、Log（日志）。
// Cube 连接名由 AddCube 注册为 MapTo=Membership，自动继承这里的连接与驱动类型。
DAL.AddConnStr("Membership", defaultConnectionString, null, dbProvider);
DAL.AddConnStr("Log", defaultConnectionString, null, dbProvider);

// 业务实体连接名由 Model.xml 的 <ConnName>Default</ConnName> 生成到 [BindTable(ConnName="Default")]，
// 与 appsettings 的 ConnectionStrings:Default 对齐，无需运行期再做绑定。

// 反代真实 IP 必须最先还原，后面的审计中间件与 A1 白名单才能拿到客户端地址。
if (useForwardedHeaders) app.UseForwardedHeaders();

// CORS 尽量靠前：预检 OPTIONS 请求不带任何凭据，必须在鉴权类中间件之前短路返回。
if (corsOrigins.Length > 0) app.UseCors("IqcFrontend");

// 审计上下文：把当前登录用户与来源 IP 压入 AuditContext，实体 OnInsert/OnUpdate 钩子据此写留痕字段。
// 必须在 UseCube 之前，保证业务 SPA、Cube 后台、外部接口三条链路都能取到同一份身份。
// 自建运维页已迁入 Cube 皮肤 SPA，统一走 Bearer，不再需要 iqc_at Cookie 桥（见 Doc/21）。
app.UseMiddleware<AuditContextMiddleware>();

// 启用 Cube 自动后台；IWebHostEnvironment 用于视图/静态资源定位
app.UseCube(app.Environment);

// 皮肤选择：官方 Vue 与 IQC 自建皮肤 DLL 共存，UseCube 已完成注册，这里只设置 Forced。
// 留空 = 由 CubeSetting.SpaSkin 决定；显式 Vue = 回退官方皮肤（自建五页不可用）。
var spaSkin = app.Configuration["Iqc:SpaSkin"];
if (String.Equals(spaSkin, IqcSkinService.SkinName, StringComparison.OrdinalIgnoreCase))
    app.UseIqcSkin(app.Environment);
else if (!String.IsNullOrWhiteSpace(spaSkin))
    app.UseCubeSkin(app.Environment, spaSkin);

// Cube 扫描生成菜单后校正五个自建页入口；保留菜单 ID，只改 Url/Visible/NewWindow（Doc/21）。
IqcMenuMigrator.RemovePhantomMenus();
IqcMenuMigrator.RestoreSpaMenus();

// 审计时间列默认值守护：XCode 建表给的是 DEFAULT ('0001-01-01')，而 SQL Server datetime 下限是 1753，
// 任何省略审计列的直连 INSERT 都会 Msg 242。这里统一改成 getdate()（只处理 MSSQL，幂等）。
// 放在 UseCube 之后——建表已经完成；失败不阻断启动（表结构守护属于运维兜底，不该让宿主起不来）。
try
{
    SchemaDefaultsGuard.Fix();
}
catch (Exception ex)
{
    XTrace.WriteException(ex);
}

// 官方模板（dotnet new cube）同款：UseCube 之后必须 UseAuthorization，随后才是约定路由。
app.UseAuthorization();

// 魔方 WebAPI 版依赖约定路由 {controller}/{action}/{id?}：
// 1）默认控制器是 CubeHome（不是 Index）——它负责首页/皮肤选择，裸访问 / 才能落到后台登录；
// 2）非区域控制器（SsoController 的 /Sso/Token、/Sso/UserInfo、/Sso/LoginInfo 等）全靠它匹配，
//    缺这一行这些端点会一律 404。区域控制器（/Admin/...、/Basics/...）由魔方内部注册，不受影响。
app.MapControllerRoute(name: "default", pattern: "{controller=CubeHome}/{action=Index}/{id?}");

// 自建运维页已迁入 IQC 皮肤 SPA（apps/iqc），菜单 URL /Basics/{Controller} 由皮肤动态路由承接。
// 这里不能再映射显式页面路由：控制器 Index() 只做 Redirect，显式路由会让同一 URL 进入 MVC 形成自环（Doc/21）。

// 注册属性路由的 API 控制器（[ApiController] + [Route("api/...")]），
// 与 Cube 后台约定路由并存，互不影响。
app.MapControllers();

app.Run();

/// <summary>入口类型标记：供 <c>WebApplicationFactory&lt;Program&gt;</c> 在进程内起真实宿主做 HTTP 层冒烟测试。</summary>
public partial class Program { }
