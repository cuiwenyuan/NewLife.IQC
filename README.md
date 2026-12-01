# NewLife.IQC — 来料检验追踪系统

> 版本：v1.63 ｜ 最后更新：2026-12-01 ｜ 状态：**复审决策落地（《22》v1.4）——实体工程开文档生成（24 构造补注释 + 修 CS1573/CS0419，0 警告）、TestDb.Cleanup 退避重试消除清理期偶发（连跑 3 次 366/366）** + **XC0001 整改收尾——查询条件下沉实体工程 `Finder`（14 方法/9 实体），`Col` 降级为测试专用（24→13 项），Services/Web 零句柄残留** + **NewLife 依赖全量升级到最新版（含传递依赖与 SQL Server 驱动离线化）**（`Core 12.1` / `XCode 12.4` / `Cube + Cube.Vue 6.16.2026.1128-beta0715` / `Agent 10.19`，四处强制迁移已完成，详见《08》§12.7）** + 全量默认 SQL Server + **魔方 WebAPI 版（`NewLife.Cube` + 皮肤 `NewLife.Cube.Vue`）+ Bearer 令牌认证**（2026-12-01 由 MVC 版正式切换，实测见《08》§12.7；业务层与宿主形态解耦，必要时可切回 MVC 版）+ 外部接口 A1～A5 推送模式 + A6～A8 拉取模式（IQC 主动取 ERP/OA 收货单/供应商/物料，手动+定时） + **接口契约统一到零依赖工程 `NewLife.IQC.Contracts`（服务端与取数代理共用一份定义，`ContractSingleSourceTests` 守卫）** + 接口日志/重放 B1 + 报告导出 B2（**含水印 C4 + 查询页批量导出 UI**）+ 报告发送 B3（**+ Email/SMTP 渠道，参数见《13》§8.1**） + **统计分析 B4 + 工作台 C1 + 供应商联系人 C2 + 变更日志 C3** + **检验台账导出（多单一表 xlsx）** + **匿名健康探针 `/health` + `/health/ready`** + **可配置文件日志归档（默认关）** + **录入页 RC 搜索带入 + 阶段三逐件录入（支持录入阶段直接上传缺陷照片、存草稿后自动落库）** + **复检前端入口（查询页 / 报告页「发起复检」，次数 +1 新单）** + Cube 后台（WebAPI 版 + Vue 皮肤 + 基础数据区）+ 业务表统一审计字段（24 张表，含 DB 级 NOT NULL+DEFAULT）已落地 + **竞品驱动增强（C-1～C-5 缺陷字典/照片分类/关键项依据/让步边界/包装标识模板、C-9 生产批号、C-10 轻量整改、C-11 缺陷分析）**（24 张表，增量迁移脚本 `Doc/sql/18-*.sql`～`27-*.sql`；**ID 字段统一为 `Id`/`XxxId`**；**23 号预置 F152A1 模板的外观 19 项 + 性能测试 3 项、24 号预置尺寸/测量 11 项与通用默认方案 33 明细；25 号统一主键为自增 Id；录入页接常用公差/检具下拉并展示接受标准；性能抽检件数默认 0（该类不检），件数 0 时阶段二配置区折叠提示、勾选全入口联动取消、阶段三隐藏；26 号分类模板：外观/功能/测量三模板按产品族/规格族复用、料号三槽位例外覆盖、建单汇总检测冲突（详见《19》）；**27 号料号尺寸规格长表**：测量项标准值按料号提供，Excel 长表模板下载 + 批量导入（逐行校验、整批落库、错误行反馈、幂等 upsert、ChangeLog），**从料号复制**（项目可勾选 + 目标批量粘贴 + 覆盖/跳过/报错 + 连带测量模板）、单料号 Excel 导出，缺规格报错中断建单，详见《20》**） + **业务权限点受控（审核/删除/整改复用魔方菜单授权，11 条隐藏权限资源自动登记，前端按 `/api/auth/me` 显隐按钮）** + **主键铁律（全部业务表主键统一自增 Id，业务码唯一索引；Supplier/InspectItemDict/DefectDict 已由迁移脚本 25 号迁出自然键主键，反射测试守卫）** ｜ 单测 **366 项全通过（连跑 3 次）** ｜ 前端单测 **59 项全通过**

> 程序集版本：`1.0.2026.1201`（NewLife 正式版规则 `{主版本}.{子版本}.{年}.{月日}`；与本文件的文档版本号 v1.63 不同）。

## 项目类型
- **后端**：ASP.NET Core 8 + **NewLife.Cube 6.16.2026.1128-beta0715（魔方 WebAPI 版）+ NewLife.Cube.Vue 1.0.2026.1128-beta0715（皮肤包）** + NewLife.XCode 12.4.2026.1201（ORM）。★ `NewLife.Cube`（WebAPI 版）与 `NewLife.Cube.Core`（MVC 版）**同版本号、同程序集名，二选一**，同时引用必 `CS0433`；Web 与 Tests 两个工程必须引同一个包；**Cube 与 Cube.Vue 必须同批次升级**。
  - **版本现状（2026-12-01 全量升级）**：`Core 12.1.2026.1201` / `XCode 12.4.2026.1201` / `Cube + Cube.Vue 6.16.2026.1128-beta0715` / `Agent 10.19.2026.1201`。这四者是一个**绑定组合**，单独升任一个都会崩：只升 XCode → 启动 `MissingMethodException: Meta.get_Interceptors`；只升 Core → `TypeLoadException: get_Id`；只升 Agent → 把 Core 12.1 拖进测试进程导致大批失败。详见《08》§12.7。
  - **旧红线已退休**：Core 12.1 的 `IManageUser` 是**新增** `Id`（`ID` 保留并标记过时），XCode 12.4 的 `User` 两者都实现，反射探针已实证。
  - **beta 风险**：Cube/Cube.Vue 目前只能取 beta（稳定版尚未跟上 XCode 12.4）。稳定版发布后换回同批次正式版，并重跑"真起宿主 + `/health`"验证。
  - **传递依赖也已拉到最新稳定**（2026-12-01）：Cube beta 的 nuspec 还钉着旧 beta，已用显式引用覆盖为 `NewLife.Office 1.6.2026.1201` / `NewLife.Remoting 4.1.2026.1201` / `NewLife.Stardust(.Extensions) 3.11.2026.1201`；`NewLife.AI` 全生态只有 beta，保持 `1.7.2026.1026-beta0221`。
  - **查询条件写法（2026-12-01 起强制，v1.61 调整）**：Services/Web 一律调 `实体.Finder.方法(...)`（如 `InspectionOrder.Finder.FindAllInRange(start, end)`），条件组装收在实体工程 `Queries/EntityQueries.cs` 内——XCode 12.4 的 `XC0001` 分析器要求「字段句柄只能在实体程序集内使用，应用层改调实体查询方法」。`实体.Col.字段` 降级为**测试专用**断言句柄（`Fields/EntityFields.cs`，13 项）。不用生成器 `FindAllByXxx` 替代是因为它会先命中实体缓存（`SysParam` 水位由 SyncAgent 另进程写，读缓存会旧）；不用基类 `Entity<T>.Query`（IQueryable）是因为其翻译器翻不出条件时会**静默丢条件**。`EntityFieldsTests` 三道守卫 + `EntityFinderTests` 5 项锁语义。
  - **SQL Server 驱动随包走**：XCode 找不到 `System.Data.SqlClient.dll` 时会**启动期联网**下载（内网不通）。已显式引用 `System.Data.SqlClient 4.9.1`，驱动落在发布产物 `runtimes/`，实测不再联网、不再生成 `bin/Plugins/`。
- **数据库（全部默认 SQL Server）**：
  - 业务库 `Default` 与 Cube 系统库 `Membership`（用户/角色/菜单/令牌）、`Log`（日志）、`Cube`（`MapTo=Membership`）全部指向 `IQC` 库，三份 appsettings 同值。
  - 连接串双写：`ConnectionStrings:*` 与 XCode 原生 `NewLife:Data:*` 保持一致，由配置测试锁定。
  - 关键：XCode 不会从 MSSQL 连接串自动推断驱动类型（缺省为 SQLite），`Program.cs` 对 `Default`/`Membership`/`Log` 均显式 `DAL.AddConnStr(name, conn, null, "SqlServer")`；启动日志出现 `Default`/`Membership`/`Log`/`Cube` 四行 `/SqlServer` 才算切换成功。
  - 临时覆盖：环境变量 `ConnectionStrings__Default` 等（如需 SQLite 联调）。
  - 单元测试：仍用每测试唯一连接的临时 SQLite（`TestDb.NewDb()`），与运行库解耦。
- **前端**：Vue 3 + Element Plus + Vite（自建业务 SPA，位于 `src/NewLife.IQC.Frontend/`）。
  - 页面：`/workbench`（**首页**，待办工作台）· `/entry`（检验录入，阶段一 **RC 搜索 → 列表选行带入** + 手工兜底）· `/history`（检验查询）· `/statistics`（统计看板，旧 `/stats` 重定向）· `/report/:orderId`（检验报告）· `/supplier-report`（供应商只读报告）· `/supplier-contact`（供应商联系人，管理员/主管/QE）· `/change-log`（变更日志，管理员/主管/QE）· `/integration-log`（接口日志 + 手工重放，仅管理员）；`/` 重定向到 `/workbench`。
  - 需要 **Node.js 18+**（本机当前用官方 LTS **v26.13.1**，便携版装在 `C://Users//Troy//Apps//node`，已加入用户 PATH）。
- **Cube 后台（MVC 版，服务端渲染的 Razor 界面）**：入口 `http://localhost:5131/`（`dotnet run` 后的地址），登录页 `/Admin/User/Login`，账号 `admin`（Cube 初始密码为 `admin`，**本项目开发库已改为非默认密码，请向管理员获取**）；基础数据维护在「基础数据」菜单下（`/Basics/{Controller}`）。与本项目业务 SPA 相互独立。包选型与路由约束见《08》§10.1，自建区域两条硬约束见 §10.2。
- **业务 SPA 认证**（2026-11-17 由 Bearer 改为 Cookie）：复用魔方自带 OAuth2 —— `POST /Sso/Token`（密码模式）拿 JWT → `GET /Sso/Verify` 换 `.Cube.Session` 会话 Cookie → 之后所有 `/api/*` 靠 Cookie 认证。客户端凭据来自后台「Cube 区域 → 应用」（`OAuthApp`，需 `Enable=1` 且 `Scopes` 含 `password`），开发期用 `iqc-spa` / `IQC-SPA-DEV-SECRET`，**上线前必须改为真实密钥**。详见《08》§11。
- **宿主形态可切换**（2026-11-17 建解耦层，2026-12-01 正式切到 WebAPI 版）：业务 API 不引用任何 Cube 认证类型，只依赖 `Security/ICurrentUserProvider`（实现在 `CubeCurrentUserProvider`）；前端的登录入口策略化，`VITE_AUTH_MODE=mvc|webapi` 切换（**默认 `webapi`**）。三个自建后台运维页（`/Basics/DataPull`、`/Basics/InspectPlanBinding`、`/Basics/DimensionSpecImport`）在 WebAPI 版下靠显式路由 + `Security/TokenCookieBridgeMiddleware` 把同源 `iqc_at` Cookie 还原成 Bearer，详见《08》§12.7。
- **外部系统接口**：`api/integrations/*` 走独立认证（请求头 `X-IQC-AppId` + `X-IQC-Token`，IP 白名单可选），配置在 `Iqc:ExternalApi`；生产部署前必须替换 `CHANGE_ME_EXTERNAL_API_TOKEN` 并填实际内网 IP。详见《08》§2.1。
- **两种对接形态**：推送（ERP/OA 调 `POST /api/receipt`、`/api/integrations/suppliers|item-masters`，A1～A5）+ 拉取（IQC 按水位调上游接口取数：`POST /api/integrations/{receipts,suppliers,item-masters}/pull`，内部按钮走 `POST /api/sync/receipts`）；定时任务默认关闭，配置在 `Iqc:ReceiptSync` / `Iqc:MasterDataPull`。三条链路的手动触发入口：录入页同步横幅（收货单）+ Cube 后台「基础数据 → 主数据拉取」`/Basics/DataPull`（三类全有）。详见《08》§2.5。
- **部署**：公司内网 Windows Server，私有化。

## 目录结构
```
<仓库根>/
├─ .config/dotnet-tools.json     # ★ 开发工具版本清单（rollForward=false，换机器 dotnet tool restore）
├─ tools/
│  ├─ gen-entities.sh            # ★ 重新生成实体（锁定落点与生成器版本，见《13》§5.4）
│  └─ release.sh                 # 发布打包
└─ src/
   ├─ NewLife.IQC/               # 主解决方案
   │  ├─ NewLife.IQC.sln              # 解决方案
   │  ├─ NewLife.IQC.Entities/        # 实体工程：生成物与手写区同处一目录，靠命名区分
   │  │  ├─ Model.xml                 # ★ 数据模型单一事实源，任何表/字段变更先改这里
   │  │  ├─ *.cs / *.Biz.cs           # xcode 生成的实体（勿手改）
   │  │  ├─ Model.htm                 # 自动生成的数据字典
   │  │  ├─ Audit/                    # ★ 审计字段填充层：AuditUser / AuditContext / AuditStamp + {Entity}.Audit.cs
   │  │  ├─ Fields/                   # ★ 字段句柄别名 Col（仅单元测试断言用，见《07》§1.1）
   │  │  ├─ Queries/                  # ★ 数据层查询 Finder（Services/Web 拼条件的唯一入口，见《07》§1.1）
   │  │  └─ State/                    # 启停默认值兜底（EnableStamp / EntityDefaults）
   │  ├─ NewLife.IQC.Contracts/       # ★ 对外接口契约（零依赖纯 POCO）：服务端与取数代理共用同一份定义
   │  │  ├─ ReceiptContracts.cs       #   收货链路 API-00/05/07：ReceiptSyncItem / Line / Page、ReceiptCancelRequest
   │  │  ├─ MasterDataContracts.cs    #   主数据 API-02/03/08/09：SupplierSyncItem、ItemMasterSyncItem、分页返回
   │  │  ├─ SyncResults.cs            #   响应体：ReceiptGenResult / MasterDataSyncResult / SyncItemResult
   │  │  └─ ApiError.cs               #   统一错误响应体
   │  └─ NewLife.IQC.Web/             # Web 工程（入口 + Cube 后台）
   │     ├─ Program.cs
   │     ├─ Areas/Basics/             # ★ Cube 后台「基础数据」区：BasicsArea + Controllers/ 下 7 个 EntityController<T>
   │     │                            #   命名空间须满足 <区域类命名空间>.Controllers，且控制器打 [BasicsArea]（见《08》§10.2）
   │     ├─ Reporting/                # 报告导出/发送：ReportText/ReportFormat/Excel/PDF/ZIP/字体解析/邮件正文
   │     ├─ Controllers/Api/          # 业务 API（属性路由，IqcPermission 授权）
   │     ├─ Security/                 # 宿主无关认证 + 审计上下文中间件（AuditContextMiddleware）
   │     ├─ appsettings.json          # 基底默认（SQL Server）
   │     ├─ appsettings.Development.json  # 开发环境（同为 SQL Server）
   │     ├─ appsettings.Production.json   # 生产环境（SQL Server，可用环境变量 ConnectionStrings__Default 覆盖）
   │     ├─ App_Data/                 # 缺陷照片落盘目录（含 .gitkeep）
   │     └─ SystemWebCompat.cs        # 兼容垫片（说明见文件内）
   ├─ NewLife.IQC.Frontend/       # Vue3 前端（略，见下方前端章节）
   └─ NewLife.IQC.SyncAgent/      # ★ 取数代理（独立 Console 服务，部署在 ERP/OA 一侧）
      ├─ Config/                  # SyncAgentSetting（业务配置）+ SyncState（水位）
      ├─ Contracts/               # 已移除：契约统一到 src/NewLife.IQC/NewLife.IQC.Contracts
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

> 📖 **前后端一起启动的完整步骤、端口约定、自检命令与排错清单见《[13-本地开发与调试指南](Doc/13-本地开发与调试指南.md)》；上线步骤、环境变量、密钥轮换与验收见《[18-生产部署清单](Doc/18-生产部署清单.md)》。**

> 📖 **所有业务表（24 张，含接口/发送日志）的创建人/创建时间/最后更新人/最后更新时间等 8 个字段是统一规范，业务代码不要手写；这些列在数据库层面已 `NOT NULL` + `DEFAULT`，绕过实体层的写入也不会留空；另有统一启停标志 `Enable`（24 表，停用而非删除）、3 个通用标志字段（`SortCode`/`Deleted`/`Enabled`，与 `Enable` 独立不联动）+ 物理表名统一 `IQC_` 前缀（与魔方表区分，类名不变）。规则见《[14-业务表审计字段规范](Doc/14-业务表审计字段规范.md)》。**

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
> Cube 系统库（Membership/Log/Cube）与业务库同指 `IQC` 库，均由 XCode 自动建表；历史 SQLite 系统库已归档于 `bin/Data/_obsolete_sqlite_20261116/`。

## 重新生成实体（数据模型变更后）
```
cd "/c/Users/Troy/WorkBuddy/NewLife.IQC"
bash tools/gen-entities.sh
```
> 落点与生成器版本都写死在脚本里：`xcodetool` 由 `.config/dotnet-tools.json` 钉死（`rollForward: false`），生成物固定落在 `src/NewLife.IQC/NewLife.IQC.Entities/`，不用手敲 `xcode`、也不用记该 cd 到哪。
> `bash tools/gen-entities.sh --check` 校验生成物与 `Model.xml` 是否同步（有差异退出码 2，可接 CI）。详见《13》§5.4。

## 测试命令
- 单元测试 / 集成测试：xUnit，位于 `NewLife.IQC.Tests/`
  ```bash
  cd src/NewLife.IQC
  dotnet test NewLife.IQC.Tests/NewLife.IQC.Tests.csproj
  ```
  若宿主进程锁定 `bin`，按《12》改用 `dotnet build -o /c/tmp/iqctest --no-incremental` + `dotnet vstest`。
- 前端单元测试（Vitest + jsdom，2026-11-23 新增）：
  ```bash
  cd src/NewLife.IQC.Frontend
  npm run test          # 基线 59 项；配置见 vitest.config.ts（复用 vite 的 alias 与 vue 插件）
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
cd "/c/Users/Troy/WorkBuddy/NewLife.IQC"
git tag v1.0.2026.1130
git push origin v1.0.2026.1130
```

CI 会先跑后端 build/test、前端 typecheck/test，再由 `tools/release.sh` 打包并发布 GitHub Release。版本号遵循 NewLife 正式版 `{主版本}.{子版本}.{年}.{月日}`，**以 5 个 csproj 里统一的 `<Version>` 为唯一事实源**（打 tag 用 tag 名，手动触发留空则取 csproj；脚本不再自己拼日期——`%-m%-d` 在 12 月 1 日会拼出歧义的 `121`）；SDK 由仓库根 `global.json` 固定为 `8.0.424`。

产物：

- `iqc-<版本>-web-win-x64-fdd.zip`：Web 后端框架依赖版
- `iqc-<版本>-web-win-x64-selfcontained.zip`：Web 后端自包含版
- `iqc-<版本>-syncagent-win-x64-fdd.zip`：SyncAgent 框架依赖版
- `iqc-<版本>-syncagent-win-x64-selfcontained.zip`：SyncAgent 自包含版
- `iqc-<版本>-frontend-dist.zip`：Vue 前端静态站点
- `SHA256SUMS.txt`：校验和

本地试打包：`bash tools/release.sh 1.0.2026.1130`。产物落在 `publish/`（已 gitignore，不入库）。脚本对每一形态都发布到带时间戳的暂存目录（`publish/.staging-<时间戳>/`），前端也直接 `--outDir` 构建到暂存目录并强制清空，避免把本地 `dist/` 里的历次旧构建打进发布包。发布包不会自动改库，已有库升级仍按《18-生产部署清单》顺序执行增量迁移脚本。

## AI 协作声明
- 本仓库后端严格遵循 NewLife Skill 规范（官方仓库：https://github.com/newlifex/newlife.skills）：
  - 工作区活动子集 `.workbuddy/skills/`（`newlife-global-standards` / `project-architecture` / `testing-strategy` / `code-review` / `xml-comment-enrichment` 等）；
  - 机器级完整集 `C:\Users\Troy\WorkBuddy\NewLife.Skills.WorkBuddy`（`xcode-conventions` / `cube-conventions` / `xcode-data-modeling` 等）。
- 数据模型以 `NewLife.IQC.Entities/Model.xml` 为唯一事实源，实体类一律由 `xcode -gen` 生成，禁止手工修改 `*.cs`。
- 设计文档位于 `Doc/`（`01-需求规格说明书` ~ `04-页面结构与交互设计`，`05` 为合规审计，`06` 为工作区 Skills 检查与调整，`18` 为生产部署清单，`19` 分类模板、`20` 料号尺寸规格、`21` 生产上线执行清单、`22` NewLife.Skills 合规复审）。
- **标准文档名映射**：`development-conventions` 规定的标准文件名与本文档库的编号名对应如下。按 `newlife-global-standards` 第 3 条「文件/目录遵循项目现有约定」，保留编号命名，不做重命名；按标准名检索时按此表换算。

  | 技能标准名 | 本项目实际文件 |
  |---|---|
  | `Doc/需求文档.md` | `Doc/01-需求规格说明书.md` |
  | `Doc/功能清单.md` | `Doc/12-开发进度与缺口清单.md`（**进度唯一事实源**） |
  | `Doc/架构设计.md` | `Doc/02-系统架构与技术方案.md` + `Doc/03-数据模型设计.md` + `Doc/07-应用服务层设计.md` |
- **对外对接**：《[17-外部系统对接手册](Doc/17-外部系统对接手册（ERP-OA数据同步）.md)》—— 认证头、五个端点字段表、C# 客户端示例；取数代理的实现与部署见 `src/NewLife.IQC.SyncAgent/README.md`。
- **编译命令**：`cd src/NewLife.IQC && dotnet build NewLife.IQC.Web/NewLife.IQC.Web.csproj`
- **测试命令**：`cd src/NewLife.IQC && dotnet test NewLife.IQC.Tests/NewLife.IQC.Tests.csproj`
- **核心项目**：`src/NewLife.IQC/NewLife.IQC.Web`（API 宿主）、`src/NewLife.IQC/NewLife.IQC.Entities`（实体工程：Model.xml 单一事实源 + 生成实体 + 审计/启停手写扩展）、`src/NewLife.IQC/NewLife.IQC.Contracts`（对外接口契约，零依赖，服务端与取数代理共用）、`src/NewLife.IQC.Frontend`（Vue3 前端）、`src/NewLife.IQC.SyncAgent`（ERP 侧取数代理）。
