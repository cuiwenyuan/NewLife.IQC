# NewLife.IQC — 来料检验追踪系统

> 版本：v1.4 ｜ 最后更新：2026-11-17 ｜ 状态：全量默认 SQL Server + Cube 认证权限 + 外部接口 A1～A5 + 接口日志/重放 B1 + 报告导出 B2 + 报告发送 B3 + Cube 后台（Vue 皮肤 + 基础数据区）已落地 ｜ 单测 138/138

## 项目类型
- **后端**：ASP.NET Core 8 + NewLife.Cube（魔方后台）+ NewLife.XCode（ORM）。
- **数据库（全部默认 SQL Server）**：
  - 业务库 `Default` 与 Cube 系统库 `Membership`（用户/角色/菜单/令牌）、`Log`（日志）、`Cube`（`MapTo=Membership`）全部指向 `IQC` 库，三份 appsettings 同值。
  - 连接串双写：`ConnectionStrings:*` 与 XCode 原生 `NewLife:Data:*` 保持一致，由配置测试锁定。
  - 关键：XCode 不会从 MSSQL 连接串自动推断驱动类型（缺省为 SQLite），`Program.cs` 对 `Default`/`Membership`/`Log` 均显式 `DAL.AddConnStr(name, conn, null, "SqlServer")`；启动日志出现 `Default`/`Membership`/`Log`/`Cube` 四行 `/SqlServer` 才算切换成功。
  - 临时覆盖：环境变量 `ConnectionStrings__Default` 等（如需 SQLite 联调）。
  - 单元测试：仍用每测试唯一连接的临时 SQLite（`TestDb.NewDb()`），与运行库解耦。
- **前端**：Vue 3 + Element Plus + Vite（自建业务 SPA，位于 `src/NewLife.IQC.Frontend/`）。
  - 需要 **Node.js 18+**（本机当前用官方 LTS **v26.13.1**，便携版装在 `C://Users//Troy//Apps//node`，已加入用户 PATH）。
- **Cube 后台**：Cube 6.16 核心包只提供 API，HTML 管理界面由皮肤包 `NewLife.Cube.Vue` 提供（Vue3 SPA，前端产物编译时嵌入 DLL，引用即生效、无需 npm 构建）。入口 `http://localhost:5131/`（`dotnet run` 后的地址），默认开发账号 `admin/admin`；基础数据维护在「基础数据」菜单下（`/Basics/{Controller}`）。与本项目业务 SPA 相互独立。约束见《08》§10.1、§10.2。
- **外部系统接口**：`api/integrations/*` 走独立认证（请求头 `X-IQC-AppId` + `X-IQC-Token`，IP 白名单可选），配置在 `Iqc:ExternalApi`；生产部署前必须替换 `CHANGE_ME_EXTERNAL_API_TOKEN` 并填实际内网 IP。详见《08》§2.1。
- **部署**：公司内网 Windows Server，私有化。

## 目录结构
```
src/NewLife.IQC/
├─ NewLife.IQC.sln            # 解决方案
├─ Entities/                 # XCode 单一事实源与生成产物（Model.xml -> xcode -gen）
│  ├─ Model.xml              # ★ 数据模型单一事实源，任何表/字段变更先改这里
│  ├─ *.cs / *.Biz.cs        # xcode 生成的实体（勿手改）
│  └─ Model.htm              # 自动生成的数据字典
└─ NewLife.IQC.Web/          # Web 工程（入口 + Cube 后台）
   ├─ Program.cs
   ├─ Areas/Basics/               # ★ Cube 后台「基础数据」区：BasicsArea + Controllers/ 下 7 个 EntityController<T>
   │                              #   命名空间必须满足 <区域类命名空间>.Controllers，且控制器打 [BasicsArea]（见《08》§10.2）
   ├─ Reporting/                  # 报告导出/发送：ReportText/ReportFormat/Excel/PDF/ZIP/字体解析/邮件正文
   ├─ Controllers/Api/            # 业务 API（属性路由，IqcPermission 授权）
   ├─ appsettings.json            # 基底默认（SQL Server）
   ├─ appsettings.Development.json# 开发环境（同为 SQL Server）
   ├─ appsettings.Production.json # 生产环境（SQL Server，可用环境变量 ConnectionStrings__Default 覆盖）
   ├─ App_Data/                   # 缺陷照片落盘目录（含 .gitkeep）
   └─ SystemWebCompat.cs          # 兼容垫片（说明见文件内）
```

## 编译命令
```
cd src/NewLife.IQC
dotnet build NewLife.IQC.Web/NewLife.IQC.Web.csproj
```

## 本地运行（默认 SQL Server）
```
cd src/NewLife.IQC/NewLife.IQC.Web
dotnet run                        # Development -> SQL Server（Initial Catalog=IQC，集成认证）
dotnet run --environment Production       # 同为 SQL Server
# 临时切 SQLite 联调：
ConnectionStrings__Default="Data Source=/path/to/iqc.db" dotnet run
```
> 注：实体表由 XCode 按“首次访问时建表”（CheckTableWhenFirstUse），无需手动建库建表。
> Cube 系统库（Membership/Log/Cube）与业务库同指 `IQC` 库，均由 XCode 自动建表；历史 SQLite 系统库已归档于 `bin/Data/_obsolete_sqlite_20261116/`。

## 重新生成实体（数据模型变更后）
```
cd src/NewLife.IQC/Entities
xcode Model.xml
dotnet build
```

## 测试命令
- 单元测试 / 集成测试：xUnit，位于 `NewLife.IQC.Tests/`
  ```bash
  cd src/NewLife.IQC
  dotnet test NewLife.IQC.Tests/NewLife.IQC.Tests.csproj
  ```
- 覆盖范围（对应 `testing-strategy`）：
  - 实体元数据约定：表名与类名一致、`SupplierCode` 为主键、`IsXxx/HasXxx` 布尔命名（纯反射，不触库）；
  - 环境连接串契约：`appsettings.{Environment}.json` 开发/生产均为 SQL Server，且 `ConnectionStrings:*` 与 `NewLife:Data:*` 双写一致（配置级契约测试）；
  - 集成 CRUD：每测试唯一连接的临时 SQLite 隔离库下 `Supplier` 插入并经主键回查（验证 XCode 实体映射与自动建表，与运行库解耦）。

## AI 协作声明
- 本仓库后端严格遵循 NewLife Skill 规范（官方仓库：https://github.com/newlifex/newlife.skills）：
  - 工作区活动子集 `.workbuddy/skills/`（`newlife-global-standards` / `project-architecture` / `testing-strategy` / `code-review` / `xml-comment-enrichment` 等）；
  - 机器级完整集 `C:\Users\Troy\WorkBuddy\NewLife.Skills.WorkBuddy`（`xcode-conventions` / `cube-conventions` / `xcode-data-modeling` 等）。
- 数据模型以 `Entities/Model.xml` 为唯一事实源，实体类一律由 `xcode -gen` 生成，禁止手工修改 `*.cs`。
- 设计文档位于 `Doc/`（`01-需求规格说明书` ~ `04-页面结构与交互设计`，`05` 为合规审计，`06` 为工作区 Skills 检查与调整）。
- **编译命令**：`cd src/NewLife.IQC && dotnet build NewLife.IQC.Web/NewLife.IQC.Web.csproj`
- **测试命令**：`cd src/NewLife.IQC && dotnet test NewLife.IQC.Tests/NewLife.IQC.Tests.csproj`
- **核心项目**：`src/NewLife.IQC/NewLife.IQC.Web`（API 宿主）、`src/NewLife.IQC/Entities`（Model.xml 单一事实源）、`src/NewLife.IQC.Frontend`（Vue3 前端）。
