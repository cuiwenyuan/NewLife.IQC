# NewLife.IQC — 来料检验追踪系统

> 版本：v1.80 ｜ 最后更新：2026-12-09 ｜ 本版：产品分类（Doc/13）承载三张默认模板、料号三槽位两级解析，36 号迁移把实体表收敛到 **24 张**；模板下拉换成可搜索组件（`PlanSelect`），业务 SPA 新增「料号分类与模板」页（`/item-master`）给检验员；菜单名统一为全称（含 Cube 侧 `Menu.DisplayName` 幂等校正）；文档瘦身清掉族模型演进痕迹；自建皮肤五页菜单直达 `/Basics/{DataPull|InspectPlanBinding|DimensionSpecImport|ItemMaster|ItemCategory}`，旧 `/api/sync`、`/api/plan-binding`、`/api/dimension-spec` 收敛为 `/api/Basics/*`；`web/dist` 入库

> 程序集版本：`1.0.2026.1209`（NewLife 正式版规则 `{主版本}.{子版本}.{年}.{月日}`；文档版本号与之独立）。

## 项目类型
- **后端**：ASP.NET Core 8 + **NewLife.Cube 6.17.2026.1202（魔方 WebAPI 版）+ NewLife.Cube.Vue 1.1.2026.1202（皮肤包）** + NewLife.XCode 12.4.2026.1201（ORM）。★ `NewLife.Cube`（WebAPI 版）与 `NewLife.Cube.Core`（MVC 版）**同版本号、同程序集名，二选一**，同时引用必 `CS0433`；Web 与 Tests 两个工程必须引同一个包；**Cube 与 Cube.Vue 必须同批次升级**。
  - **版本现状（2026-12-02 起全量稳定版）**：`Core 12.1.2026.1201` / `XCode 12.4.2026.1201` / `Cube + Cube.Vue 6.17/1.1.2026.1202` / `Agent 10.19.2026.1201` / `AI 1.8.2026.1202`。这几者是一个**绑定组合**，单独升任一个都会崩：只升 XCode → 启动 `MissingMethodException: Meta.get_Interceptors`；只升 Core → `TypeLoadException: get_Id`；只升 Agent → 把 Core 12.1 拖进测试进程导致大批失败。升级验证必须「真起宿主 + `/health`」，`dotnet build` 0 错误不代表能跑。详见《06》§12.7。
  - **查询条件写法（强制）**：Services/Web 一律调 `实体.Finder.方法(...)`（如 `InspectionOrder.Finder.FindAllInRange(start, end)`），条件组装收在实体工程 `Queries/EntityQueries.cs` 内——XCode 12.4 的 `XC0001` 分析器要求「字段句柄只能在实体程序集内使用，应用层改调实体查询方法」。`实体.Col.字段` 降级为**测试专用**断言句柄（`Fields/EntityFields.cs`）。不用生成器 `FindAllByXxx` 替代是因为它会先命中实体缓存（水位由 SyncAgent 另进程写，读缓存会旧）；不用基类 `Entity<T>.Query`（IQueryable）是因为其翻译器翻不出条件时会**静默丢条件**。`EntityFieldsTests` **四道守卫**（含 2026-12-09 新增「应用层禁调生成的多行查询」源码扫描，命中直接报 `文件:行`）+ `EntityFinderTests` 5 项锁语义；主键/单键查询（`FindById`/`FindByCode`）与无条件 `FindCount()` 允许直调。
  - **SQL Server 驱动随包走**：XCode 找不到 `System.Data.SqlClient.dll` 时会**启动期联网**下载（内网不通）。已显式引用 `System.Data.SqlClient 4.9.1`，驱动落在发布产物，实测不再联网、不再生成 `bin/Plugins/`。
- **数据库（全部默认 SQL Server）**：
  - 业务库 `Default` 与 Cube 系统库 `Membership`（用户/角色/菜单/令牌）、`Log`（日志）、`Cube`（`MapTo=Membership`）全部指向 `IQC` 库，三份 appsettings 同值。
  - 连接串双写：`ConnectionStrings:*` 与 XCode 原生 `NewLife:Data:*` 保持一致，由配置测试锁定。
  - 关键：XCode 不会从 MSSQL 连接串自动推断驱动类型（缺省为 SQLite），`Program.cs` 对 `Default`/`Membership`/`Log` 均显式 `DAL.AddConnStr(name, conn, null, "SqlServer")`；启动日志出现 `Default`/`Membership`/`Log`/`Cube` 四行 `/SqlServer` 才算切换成功。
  - 临时覆盖：环境变量 `ConnectionStrings__Default` 等（如需 SQLite 联调）。
  - 单元测试：仍用每测试唯一连接的临时 SQLite（`TestDb.NewDb()`），与运行库解耦。
- **前端**：Vue 3 + Element Plus + Vite。业务 SPA 位于 `src/NewLife.IQC.Frontend/`；Cube 后台自建皮肤微应用位于 `src/NewLife.IQC/NewLife.IQC.CubeSkin/web/apps/iqc/`（官方基座 vendored，产物 `web/dist` 嵌入 DLL，见《21》）。
  - 页面：`/workbench`（**首页**，待办工作台）· `/entry`（检验录入，阶段一 **RC 搜索 → 列表选行带入** + 手工兜底）· `/history`（检验单查询）· `/receipts`（收货单查询，全员只读）· `/statistics`（统计看板，旧 `/stats` 重定向）· `/report/:orderId`（检验报告）· `/supplier-report`（供应商检验报告，供应商账号只读）· `/item-master`（料号分类与模板，管理菜单下，检验员可用）· `/supplier-contact`（供应商联系人，管理员/主管/QE）· `/change-log`（变更日志，管理员/主管/QE）· `/integration-log`（接口调用日志 + 手工重放，仅管理员）；`/` 重定向到 `/workbench`。
  - 需要 **Node.js 18+**。
- **Cube 后台**：入口 `http://localhost:5131/`（`dotnet run` 后的地址），登录页 `/Admin/User/Login`，账号 `admin`（Cube 初始密码为 `admin`，**部署后务必改为非默认密码**）；基础数据维护在「基础数据」菜单下（`/Basics/{Controller}`）。五个运维页同在菜单内直达，由 `Iqc:SpaSkin=IQC` 选择自建皮肤；`Iqc:SpaSkin=Vue` 可回退官方皮肤（自建页不可用）。详见《21》。
- **业务 SPA 认证**：业务 API 不引用任何 Cube 认证类型，只依赖 `Security/ICurrentUserProvider`；WebAPI 模式（默认）走 `/Auth/Login` 拿 Bearer 令牌，前端 `VITE_AUTH_MODE=mvc|webapi` 可切换宿主形态。详见《06》§11、§12.7。
- **外部系统接口**：`api/integrations/*` 走独立认证（请求头 `X-IQC-AppId` + `X-IQC-Token`，IP 白名单可选），配置在 `Iqc:ExternalApi`；生产部署前必须替换 `CHANGE_ME_EXTERNAL_API_TOKEN` 占位并填实际白名单 IP。详见《06》§2.1。
- **两种对接形态**：推送（ERP/OA 调 `POST /api/receipt`、`/api/integrations/suppliers|item-masters`，A1～A5）+ 拉取（IQC 按水位调上游接口取数：`POST /api/integrations/{receipts,suppliers,item-masters}/pull`，后台手动触发走 `POST /api/Basics/DataPull/PullReceipts` 等）；定时任务默认关闭，配置在 `Iqc:ReceiptSync` / `Iqc:MasterDataPull`。三条链路的手动触发统一在 Cube 后台「基础数据 → 主数据拉取」`/Basics/DataPull`；录入页同步横幅已移除（ERP 主动推送为主）。详见《06》§2.5。
- **部署**：内网 Windows Server，私有化部署；IIS 宿主（ANCM inprocess）与 Kestrel 直跑两种形态均有实测记录，见《12》§4.5。

## 目录结构
```
<仓库根>/
├─ .config/dotnet-tools.json      # ★ 开发工具版本清单（rollForward=false，换机器 dotnet tool restore）
├─ global.json                    # SDK 钉死 8.0.424
├─ .github/workflows/release.yml  # 推 v* tag 触发：后端 build/test + 前端 typecheck/test → tools/release.sh → GitHub Release
├─ Doc/                           # 设计文档 01~21 + sql/ 增量迁移脚本（18~36，按序幂等）
├─ tools/
│  ├─ gen-entities.sh             # ★ 重新生成实体（锁定落点与生成器版本，见《08》§5.4）
│  ├─ gen-inspect-init.sh/.py     # 34 号基础数据生成器（SQL 端拼 INSERT，配套 gen-inspect-source.sql）
│  ├─ check-skin-base.sh          # ★ 校验 vendored 官方前端基座是否漂移（《21》）
│  ├─ update-skin-base.sh         # 按上游 commit 更新基座（dry-run 先行）
│  └─ release.sh                  # 发布打包（5 个 zip + SHA256SUMS + release-notes）
└─ src/
   ├─ NewLife.IQC/                # 主解决方案（7 个工程，含同级目录的 SyncAgent）
   │  ├─ NewLife.IQC.sln
   │  ├─ NewLife.IQC.Entities/         # 实体工程：生成物与手写区同处一目录，靠命名区分
   │  │  ├─ Model.xml                  # ★ 数据模型单一事实源（24 张业务表），任何表/字段变更先改这里
   │  │  ├─ {Entity}.cs                  # xcode 生成（勿手改）
   │  │  ├─ {Entity}.Biz.cs             # 业务扩展区：生成器只在首次生成、之后**不再覆盖**，可手写查询与业务方法
   │  │  ├─ Default.htm                # 生成的数据字典
   │  │  ├─ Audit/                     # ★ 审计字段填充层：AuditUser / AuditContext / AuditStamp
   │  │  ├─ Config/                    # XCode.config
   │  │  ├─ Fields/                    # ★ 字段句柄别名 Col（仅单元测试断言用，见《05》§1.1）
   │  │  ├─ Queries/                   # ★ Finder 查询（Services/Web 拼条件的唯一入口，见《05》§1.1）
   │  │  ├─ Relations/                 # 实体关系只读导航属性（如料号→三张模板）
   │  │  ├─ State/                     # 启停默认值兜底（EnableStamp / EntityDefaults）
   │  │  └─ SystemWebCompat.cs         # 兼容垫片（说明见文件内）
   │  ├─ NewLife.IQC.Contracts/        # ★ 对外契约（零依赖纯 POCO），服务端与取数代理共用同一份定义
   │  │  ├─ ReceiptContracts.cs        #   收货链路 API-00/05/07：ReceiptSyncItem / Line / Page、ReceiptCancelRequest
   │  │  ├─ MasterDataContracts.cs     #   主数据 API-02/03/08/09：SupplierSyncItem、ItemMasterSyncItem、分页返回
   │  │  ├─ SyncResults.cs             #   响应体：ReceiptGenResult / MasterDataSyncResult / SyncItemResult
   │  │  └─ ApiError.cs                #   统一错误响应体
   │  ├─ NewLife.IQC.Services/         # ★ 业务编排（控制器保持薄壳，规则都在这层）
   │  │  ├─ PlanResolveService / PlanBindingService / ItemCategoryService   # 两级模板解析与绑定
   │  │  ├─ InspectionOrderSubmitService / InspectionJudger / RecheckService / DispositionService
   │  │  ├─ ReceiptService / MasterDataSyncService / DimensionSpec*Service / GaugeService
   │  │  ├─ StatisticsService / WorkbenchService / ChangeLogService / RectificationService
   │  │  ├─ Integration/               # 外部接口认证与重放
   │  │  └─ Dtos/                      # 提交/返回 DTO；ServiceResult<T> 统一成败
   │  ├─ NewLife.IQC.CubeSkin/         # ★ IQC 自建 Cube 皮肤（与 Web 同级的工程目录）
   │  │  ├─ IqcSkin.cs                 # ICubeSkin 实现：资源前缀 NewLife.IQC.CubeSkin.wwwroot
   │  │  ├─ UPSTREAM.md                # 上游 commit / NuGet 绑定 / 定制白名单
   │  │  ├─ upstream-manifest.json     # 官方文件哈希清单（git hash-object）
   │  │  ├─ web/apps/iqc/src/          # 五个运维页 + api/composables/components/styles
   │  │  └─ web/dist/                  # ★ 构建产物入库，dotnet build 不依赖 Node
   │  ├─ NewLife.IQC.Web/              # Web 工程（入口 + Cube 后台）
   │  │  ├─ Program.cs
   │  │  ├─ Areas/Basics/              # ★ Cube 后台「基础数据」区，15 个控制器：
   │  │  │                             #   10 个 EntityController<T>（方案/明细/检验项/缺陷/量具/供应商/联系人/收货/收货行/参数）
   │  │  │                             #   + 5 个自建运维页（继承 IqcOpsController，只提供 JSON）
   │  │  │                             #   命名空间须满足 <区域类命名空间>.Controllers 且打 [BasicsArea]（见《06》§10.2）
   │  │  ├─ Controllers/Api/           # 业务 API（属性路由，IqcPermission 授权）
   │  │  ├─ Background/                # 后台任务：收货拉取 / 主数据拉取 / 日志归档
   │  │  ├─ Database/                  # SchemaDefaultsGuard（启动期修审计列 DEFAULT，防 0001-01-01）
   │  │  ├─ Dtos/                      # 接口出入参
   │  │  ├─ Filters/                   # ApiExceptionFilter / ApiLogAttribute / ExternalApiAuthAttribute / IqcPermissionAttribute
   │  │  ├─ Reporting/                 # 报告导出/发送：Excel/PDF/ZIP/字体解析/邮件正文
   │  │  ├─ Security/                  # 宿主无关认证 + 审计上下文中间件（AuditContextMiddleware）
   │  │  ├─ Services/                  # IqcMenuMigrator（启动期幂等校正运维页菜单 Url/显示名/可见性）
   │  │  ├─ App_Data/ Avatars/         # 缺陷照片与头像落盘目录（含 .gitkeep）
   │  │  └─ appsettings{,.Development,.Production}.json   # 三份同值为 SQL Server，可用环境变量覆盖
   │  └─ NewLife.IQC.Tests/            # xUnit 集成/单元测试（当前基线 426 项）
   ├─ NewLife.IQC.Frontend/       # Vue3 + Element Plus 业务 SPA（src/{api,views,stores,router,types,utils}）
   └─ NewLife.IQC.SyncAgent/      # ★ 取数代理（独立 Console 服务，部署在 ERP/OA 一侧）
      ├─ Config/                  # SyncAgentSetting（业务配置）+ SyncState（水位）
      ├─ Erp/                     # IErpSource + SqlErpSource（SQL 驱动取数）
      ├─ Iqc/                     # IqcClient + 失败分级异常
      ├─ Sync/                    # ErpSyncRunner（一轮同步的编排）
      └─ README.md                # ★ 部署手册：命令、配置、SQL 约定、排错
```

## 编译命令
```
cd src/NewLife.IQC
dotnet build NewLife.IQC.Web/NewLife.IQC.Web.csproj
```

## 本地运行（默认 SQL Server）

> 📖 **前后端一起启动的完整步骤、端口约定、自检命令与排错清单见《[08-本地开发与调试指南](Doc/08-本地开发与调试指南.md)》；上线步骤、环境变量、密钥轮换与验收见《[12-生产部署清单](Doc/12-生产部署清单.md)》。**

> 📖 **所有业务表（24 张，含接口/发送日志）的创建人/创建时间/最后更新人/最后更新时间等 8 个字段是统一规范，业务代码不要手写；这些列在数据库层面已 `NOT NULL` + `DEFAULT`，绕过实体层的写入也不会留空；另有统一启停标志 `Enable`（24 表，停用而非删除）、3 个通用标志字段（`SortCode`/`Deleted`/`Enabled`，与 `Enable` 独立不联动）+ 物理表名统一 `IQC_` 前缀（与魔方表区分，类名不变）。规则见《[09-业务表审计字段规范](Doc/09-业务表审计字段规范.md)》。**

```
cd src/NewLife.IQC
dotnet run --project NewLife.IQC.Web/NewLife.IQC.Web.csproj --urls http://localhost:5131
dotnet run --project NewLife.IQC.Web/NewLife.IQC.Web.csproj --urls http://localhost:5131 --environment Production   # 同为 SQL Server
# 临时切 SQLite 联调：
ConnectionStrings__Default="Data Source=/path/to/iqc.db" dotnet run --project NewLife.IQC.Web/NewLife.IQC.Web.csproj --urls http://localhost:5131
```
> ⚠️ **必须带 `--urls http://localhost:5131`**：`launchSettings.json` 里的 `applicationUrl` 是 `5000`，
> 而前端 `vite.config.ts` 的代理默认目标是 `5131`。不带 `--urls` 时后端起在 5000，前端所有请求都会 502。
> 注：实体表由 XCode 按“首次访问时建表”（CheckTableWhenFirstUse），无需手动建库建表。
> Cube 系统库（Membership/Log/Cube）与业务库同指 `IQC` 库，均由 XCode 自动建表。

## 重新生成实体（数据模型变更后）
```
# 仓库根目录下执行
bash tools/gen-entities.sh
```
> 落点与生成器版本都写死在脚本里：`xcodetool` 由 `.config/dotnet-tools.json` 钉死（`rollForward: false`），生成物固定落在 `src/NewLife.IQC/NewLife.IQC.Entities/`，不用手敲 `xcode`、也不用记该 cd 到哪。
> `bash tools/gen-entities.sh --check` 校验生成物与 `Model.xml` 是否同步（有差异退出码 2，可接 CI）。详见《08》§5.4。

## 测试命令
- 单元测试 / 集成测试：xUnit，位于 `NewLife.IQC.Tests/`
  ```bash
  cd src/NewLife.IQC
  dotnet test NewLife.IQC.Tests/NewLife.IQC.Tests.csproj
  ```
  若宿主进程锁定 `bin`，按《07》改用 `dotnet build -o /c/tmp/iqctest --no-incremental` + `dotnet vstest`。
- 前端单元测试（Vitest + jsdom，2026-11-23 新增）：
  ```bash
  cd src/NewLife.IQC.Frontend
  npm run test          # 基线 67 项；配置见 vitest.config.ts（复用 vite 的 alias 与 vue 插件）
  ```
  覆盖纯逻辑（统计图几何、下载文件名/错误体解析、整改展示判定、尺寸公差换算 `toleranceToDeviations`）与录入 store 的关键行为（包装模板去重、让步四字段清空与校验、字典只拉一次、生产批号带入与 trim）。
  **不含 .vue 渲染测试**——那需要为 Element Plus 打一堆 stub，当前性价比低，模板正确性仍靠 `vue-tsc` + 人工点。
- 覆盖范围（对应 `testing-strategy`）：
  - 实体元数据约定：物理表名统一 `IQC_` 前缀、主键铁律（自增 `Id`，业务码唯一索引）、`IsXxx/HasXxx` 布尔命名（纯反射，不触库）；
  - 环境连接串契约：`appsettings.{Environment}.json` 开发/生产均为 SQL Server，且 `ConnectionStrings:*` 与 `NewLife:Data:*` 双写一致（配置级契约测试）；
  - 集成 CRUD：每测试唯一连接的临时 SQLite 隔离库下 `Supplier` 插入并经主键回查（验证 XCode 实体映射与自动建表，与运行库解耦）。

## 自动发布（GitHub Actions）

参考 `cuiwenyuan/NewLife.EFBM` 的 tag 发版机制：推送 `v*` tag 触发 `.github/workflows/release.yml`，也可在 Actions 页面手动触发并填版本号。

```bash
git tag v1.0.2026.1203
git push origin v1.0.2026.1203
```

CI 会先跑后端 build/test、前端 typecheck/test，再由 `tools/release.sh` 打包并发布 GitHub Release。版本号遵循 NewLife 正式版 `{主版本}.{子版本}.{年}.{月日}`，**以 7 个 csproj 里统一的 `<Version>` 为唯一事实源**（打 tag 用 tag 名，手动触发留空则取 csproj；脚本不再自己拼日期——`%-m%-d` 在 12 月 1 日会拼出歧义的 `121`）；SDK 由仓库根 `global.json` 固定为 `8.0.424`。

产物：

- `iqc-<版本>-web-win-x64-fdd.zip`：Web 后端框架依赖版（包内含 `NewLife.IQC.Web.exe` 启动器 + `web.config`）
- `iqc-<版本>-web-win-x64-selfcontained.zip`：Web 后端自包含版
- `iqc-<版本>-syncagent-win-x64-fdd.zip`：SyncAgent 框架依赖版（包内含 `NewLife.IQC.SyncAgent.exe` 控制台启动器）
- `iqc-<版本>-syncagent-win-x64-selfcontained.zip`：SyncAgent 自包含版
- `iqc-<版本>-frontend-dist.zip`：Vue 前端静态站点
- `SHA256SUMS.txt`：校验和

本地试打包：`bash tools/release.sh 1.0.2026.1209`。产物落在 `publish/`（已 gitignore，不入库）。脚本对每一形态都发布到带时间戳的暂存目录（`publish/.staging-<时间戳>/`），前端也直接 `--outDir` 构建到暂存目录并强制清空，避免把本地 `dist/` 里的历次旧构建打进发布包。发布包不会自动改库，已有库升级仍按《12-生产部署清单》§1.2 的顺序执行增量迁移脚本：`18~31 → 32/33/35 → 34 → 36`（**35 必须先于 34；36 必须在宿主升级后、首次建单前执行**）。

## AI 协作声明
- 本仓库后端严格遵循 NewLife Skill 规范（官方仓库：https://github.com/newlifex/newlife.skills），工作区技能集位于 `.workbuddy/skills/`（`newlife-global-standards` / `project-architecture` / `testing-strategy` / `code-review` / `xml-comment-enrichment` 等）。
- 数据模型以 `NewLife.IQC.Entities/Model.xml` 为唯一事实源，实体类一律由 `bash tools/gen-entities.sh` 生成，禁止手工修改 `*.cs`。
- 设计文档位于 `Doc/`（`01` 需求规格、`02` 系统架构与技术方案、`03` 数据模型、`04` 页面结构与交互、`05` 应用服务层、`06` Web API 实现、`07` 开发进度与缺口清单、`08` 本地开发与调试、`09` 业务表审计字段规范、`10` 开源 IQC 竞品分析、`11` 外部系统对接、`12` 生产部署清单、`13` 产品分类与分类模板、`14` 料号尺寸规格与 Excel 导入、`15` 生产上线执行清单、`16` Cube 官方 Issue 草稿、`17` 业务表基础数据关联关系图、`18` 料号检验维护提效、`19` 量具台账、`20` 业务表前端字段规范、`21` Cube 自建皮肤与运维页升级、`22` 规范合规审计，共 **22 篇**）；增量迁移脚本 `Doc/sql/`（18~36，按序幂等，部署序列见上）。
- **标准文档名映射**：`development-conventions` 规定的标准文件名与本文档库的编号名对应如下。按 `newlife-global-standards` 第 3 条「文件/目录遵循项目现有约定」，保留编号命名，不做重命名；按标准名检索时按此表换算。

  | 技能标准名 | 本项目实际文件 |
  |---|---|
  | `Doc/需求文档.md` | `Doc/01-需求规格说明书.md` |
  | `Doc/功能清单.md` | `Doc/07-开发进度与缺口清单.md`（**进度唯一事实源**）；另放 `Doc/功能清单.md` 仅作技能入口指针，正文不重复状态 |
  | `Doc/架构设计.md` | `Doc/02-系统架构与技术方案.md` + `Doc/03-数据模型设计.md` + `Doc/05-应用服务层设计.md` |
- **对外对接**：《[11-外部系统对接手册](Doc/11-外部系统对接手册（ERP-OA数据同步）.md)》—— 认证头、五个端点字段表、C# 客户端示例；取数代理的实现与部署见 `src/NewLife.IQC.SyncAgent/README.md`。
- **编译命令**：`cd src/NewLife.IQC && dotnet build NewLife.IQC.Web/NewLife.IQC.Web.csproj`
- **测试命令**：`cd src/NewLife.IQC && dotnet test NewLife.IQC.Tests/NewLife.IQC.Tests.csproj`
- **核心项目**：`src/NewLife.IQC/NewLife.IQC.Web`（API 宿主 + Cube 后台）、`src/NewLife.IQC/NewLife.IQC.Services`（业务编排，控制器保持薄壳）、`src/NewLife.IQC/NewLife.IQC.Entities`（实体工程：Model.xml 单一事实源 + 生成实体 + 审计/启停手写扩展）、`src/NewLife.IQC/NewLife.IQC.Contracts`（对外契约，零依赖，服务端与取数代理共用）、`src/NewLife.IQC/NewLife.IQC.CubeSkin`（自建皮肤，`web/dist` 入库并嵌入 DLL）、`src/NewLife.IQC/NewLife.IQC.Tests`（xUnit 442 项）、`src/NewLife.IQC.Frontend`（Vue3 业务 SPA）、`src/NewLife.IQC.SyncAgent`（ERP 侧取数代理）。
