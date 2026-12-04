# NewLife.IQC — 来料检验追踪系统

> 版本：v1.75 ｜ 最后更新：2026-12-04（v1.75：**SyncAgent 三种数据独立时间范围**——`SyncAgent.config` 新增 6 个按类型覆盖项（Supplier/ItemMaster/Receipt × InitialBackfillDays/OverlapMinutes），0=沿用全局，旧配置零变化；ErpSyncRunner.Since 按类型解析；测试 +2（覆盖生效/沿用全局两侧），后端 388/388；Doc/11 v1.4、SyncAgent README 配置表与水位语义同步；v1.74：**新增收货单查询页 `/receipts`（全员只读）**——按收货单号/供应商编码/料号三条件模糊查询（料号经收货单行过滤，Receipt.Finder.SearchForQuery 真·分页），抬头+行展开主子表，行关联检验单（首检+复检多张）按权限链接直达 /entry（EnterResult）或 /report（ViewReport），无权限降级纯文本；后端 GET /api/receipt/query 仅挂 EntityAuthorize（登录即可，需求口径「所有人可查」），Finder 批查免 N+1；Doc/04 v1.27 §4.11、Doc/06 v2.57 §5.2；v1.73：**独立部署方案 B 生产实测跑通、文档定版**——`appsettings.json` 预填 `Cors:AllowedOrigins=["http://iqc.waiglobal.com.cn"]`；Doc/12 v1.28 §4.5.6 补实测记录（登录 404 踩坑判据、覆盖发布回填清单）、Doc/15 v1.3 §四补 CORS 勾选、§六改 A/B 双方案含验证判据；v1.72：**修复独立部署登录 404**——实测发现 auth.ts 登录请求用独立 axios 实例 `baseURL: ''` 绕过 apiBase，打到前端自身域名 → `POST /Auth/Login 404`；修复：认证实例改用「apiBase 剥掉末尾 `/api`」得到的后端站点根（认证端点在根路径无 `/api` 前缀），apiBase 留空行为不变；Doc/12 v1.27；v1.71：**前端免 URL Rewrite 独立部署**——后端 API 地址做成前端运行时配置（`public/config.js` 的 apiBase，随 dist 发布、部署后改文件免重建；http.ts 三级解析：config.js > VITE_API_BASE > 同域 /api），后端新增 CORS（appsettings `Cors:AllowedOrigins`，默认空=关闭零变化），跨域认证走 Bearer；Doc/12 v1.26 §4.5.6 方案 B；v1.70：**35 号脚本「时间审计列 DEFAULT 修复守护」**——用户生产库 34 号初始化实测报 Msg 242 datetime out-of-range，根因实锤为 XCode 12.4.2026.1201 自动建表给 26 张 IQC_ 表的 CreateTime/UpdateTime 写了 `('0001-01-01')` 毒 DEFAULT（datetime2 最小值超出 datetime 下限 1753；应用自身 AuditStamp 显式赋值不受影响，仅省略审计列的 INSERT 炸）。35 号幂等扫描重建 getdate()（毒库 52 处全修 + 本地库 0 处幂等 + 修复后 34 号全量灌入实测）；部署序列定版 **18~31 → 32 → 33 → 35 → 34**；Doc/09 v1.28、Doc/12 v1.25；v1.69：**Doc 目录连续重排 01~20**——删除留下的空洞抹平（07→05、08→06、12→07、13→08、14→09、15→10、17→11、18→12、19→13、20→14、21→15、24→16、25→17、26→18、27→19、28→20），全仓约 450 处引用（文档互引/代码注释/前端/SQL 脚本）单遍映射同步，各文档自标题同步；v1.68：**新增 Doc/20《业务表前端字段规范》**——列表/新增/编辑字段规则升格为独立规范（兼容字段三处全隐形、Enable 与业务状态新增移除编辑保留、审计留痕 8 列一律移除），以后所有业务表 CRUD 控制器照抄模板；Doc/09 v1.27 §11 保留决策记录；v1.67：**收货建单无方案降级**——推送 API-00 与拉取 API-07 共用建单口径，无方案/未发布/停用不再 400 中断，降级建空单（PlanId=0、无快照行）+ `noPlanWarnings[]` 警告，QE 录入页首次手动配置，与前端「未配置方案可手动添加检验项」口径对齐；缺物料主数据仍 400；Doc/01 v1.4、Doc/02 v1.5、Doc/06 v2.56；v1.66：34 号脚本——检验项目字典与检验方案模板初始化（从开发库抽离生成器 tools/gen-inspect-init.sh））｜ 状态：**功能完备、生产已部署**。技术栈：ASP.NET Core 8 + NewLife.Cube（魔方 WebAPI 版 + Vue 皮肤）+ XCode + SQL Server；前端 Vue 3 + Element Plus。功能：收货/检验全流程（录入 → 审核 → 处置 → 复检）、检验方案模板化（外观/功能/测量三类按产品族/规格族复用）、料号尺寸规格 Excel 导入、统计看板与工作台、报告导出（Excel/PDF/批量 ZIP，含水印）与多渠道发送、供应商联系人/变更日志/接口日志重放、ERP/OA 对接（推送 + 拉取双模式）、业务权限点受控、业务表统一审计字段（26 张表）、几千米料检验维护提效（LN 物料组自动归族 + 缺规格就地补录，Doc/18）、量具台账与校准有效期约束（Doc/19，提交硬拦截过期量具）。增量迁移脚本 `Doc/sql/18-*.sql`～`35-*.sql`（35 号先于 34 号）（主键铁律：自增 Id + 业务码唯一索引；ID 命名统一 Id/XxxId；检验项目与检验方案模板基础数据预置——34 号基础数据初始化：34 检验项/4 方案/56 明细（冒烟测试数据已剔除）+ 11 条检具台账（IQC检验模板.xls 检具下拉预置）+ 16 条缺陷字典，幂等防重）。 ｜ 后端单测 **386 项全通过** ｜ 前端单测 **67 项全通过**

> 程序集版本：`1.0.2026.1201`（NewLife 正式版规则 `{主版本}.{子版本}.{年}.{月日}`；与本文件的文档版本号 v1.65 不同）。

## 项目类型
- **后端**：ASP.NET Core 8 + **NewLife.Cube 6.17.2026.1202（魔方 WebAPI 版）+ NewLife.Cube.Vue 1.1.2026.1202（皮肤包）** + NewLife.XCode 12.4.2026.1201（ORM）。★ `NewLife.Cube`（WebAPI 版）与 `NewLife.Cube.Core`（MVC 版）**同版本号、同程序集名，二选一**，同时引用必 `CS0433`；Web 与 Tests 两个工程必须引同一个包；**Cube 与 Cube.Vue 必须同批次升级**。
  - **版本现状（2026-12-02 起全量稳定版）**：`Core 12.1.2026.1201` / `XCode 12.4.2026.1201` / `Cube + Cube.Vue 6.17/1.1.2026.1202` / `Agent 10.19.2026.1201` / `AI 1.8.2026.1202`。这几者是一个**绑定组合**，单独升任一个都会崩：只升 XCode → 启动 `MissingMethodException: Meta.get_Interceptors`；只升 Core → `TypeLoadException: get_Id`；只升 Agent → 把 Core 12.1 拖进测试进程导致大批失败。升级验证必须「真起宿主 + `/health`」，`dotnet build` 0 错误不代表能跑。详见《06》§12.7。
  - **查询条件写法（强制）**：Services/Web 一律调 `实体.Finder.方法(...)`（如 `InspectionOrder.Finder.FindAllInRange(start, end)`），条件组装收在实体工程 `Queries/EntityQueries.cs` 内——XCode 12.4 的 `XC0001` 分析器要求「字段句柄只能在实体程序集内使用，应用层改调实体查询方法」。`实体.Col.字段` 降级为**测试专用**断言句柄（`Fields/EntityFields.cs`）。不用生成器 `FindAllByXxx` 替代是因为它会先命中实体缓存（水位由 SyncAgent 另进程写，读缓存会旧）；不用基类 `Entity<T>.Query`（IQueryable）是因为其翻译器翻不出条件时会**静默丢条件**。`EntityFieldsTests` 三道守卫 + `EntityFinderTests` 5 项锁语义。
  - **SQL Server 驱动随包走**：XCode 找不到 `System.Data.SqlClient.dll` 时会**启动期联网**下载（内网不通）。已显式引用 `System.Data.SqlClient 4.9.1`，驱动落在发布产物，实测不再联网、不再生成 `bin/Plugins/`。
- **数据库（全部默认 SQL Server）**：
  - 业务库 `Default` 与 Cube 系统库 `Membership`（用户/角色/菜单/令牌）、`Log`（日志）、`Cube`（`MapTo=Membership`）全部指向 `IQC` 库，三份 appsettings 同值。
  - 连接串双写：`ConnectionStrings:*` 与 XCode 原生 `NewLife:Data:*` 保持一致，由配置测试锁定。
  - 关键：XCode 不会从 MSSQL 连接串自动推断驱动类型（缺省为 SQLite），`Program.cs` 对 `Default`/`Membership`/`Log` 均显式 `DAL.AddConnStr(name, conn, null, "SqlServer")`；启动日志出现 `Default`/`Membership`/`Log`/`Cube` 四行 `/SqlServer` 才算切换成功。
  - 临时覆盖：环境变量 `ConnectionStrings__Default` 等（如需 SQLite 联调）。
  - 单元测试：仍用每测试唯一连接的临时 SQLite（`TestDb.NewDb()`），与运行库解耦。
- **前端**：Vue 3 + Element Plus + Vite（自建业务 SPA，位于 `src/NewLife.IQC.Frontend/`）。
  - 页面：`/workbench`（**首页**，待办工作台）· `/entry`（检验录入，阶段一 **RC 搜索 → 列表选行带入** + 手工兜底）· `/history`（检验查询）· `/statistics`（统计看板，旧 `/stats` 重定向）· `/report/:orderId`（检验报告）· `/supplier-report`（供应商只读报告）· `/supplier-contact`（供应商联系人，管理员/主管/QE）· `/change-log`（变更日志，管理员/主管/QE）· `/integration-log`（接口日志 + 手工重放，仅管理员）；`/` 重定向到 `/workbench`。
  - 需要 **Node.js 18+**。
- **Cube 后台**：入口 `http://localhost:5131/`（`dotnet run` 后的地址），登录页 `/Admin/User/Login`，账号 `admin`（Cube 初始密码为 `admin`，**部署后务必改为非默认密码**）；基础数据维护在「基础数据」菜单下（`/Basics/{Controller}`）。与本项目业务 SPA 相互独立。包选型与路由约束见《06》§10.1，自建区域两条硬约束见 §10.2。
- **业务 SPA 认证**：业务 API 不引用任何 Cube 认证类型，只依赖 `Security/ICurrentUserProvider`；WebAPI 模式（默认）走 `/Auth/Login` 拿 Bearer 令牌，前端 `VITE_AUTH_MODE=mvc|webapi` 可切换宿主形态。详见《06》§11、§12.7。
- **外部系统接口**：`api/integrations/*` 走独立认证（请求头 `X-IQC-AppId` + `X-IQC-Token`，IP 白名单可选），配置在 `Iqc:ExternalApi`；生产部署前必须替换 `CHANGE_ME_EXTERNAL_API_TOKEN` 占位并填实际白名单 IP。详见《06》§2.1。
- **两种对接形态**：推送（ERP/OA 调 `POST /api/receipt`、`/api/integrations/suppliers|item-masters`，A1～A5）+ 拉取（IQC 按水位调上游接口取数：`POST /api/integrations/{receipts,suppliers,item-masters}/pull`，内部按钮走 `POST /api/sync/receipts`）；定时任务默认关闭，配置在 `Iqc:ReceiptSync` / `Iqc:MasterDataPull`。三条链路的手动触发入口：录入页同步横幅（收货单）+ Cube 后台「基础数据 → 主数据拉取」`/Basics/DataPull`（三类全有）。详见《06》§2.5。
- **部署**：内网 Windows Server，私有化部署；IIS 宿主（ANCM inprocess）与 Kestrel 直跑两种形态均有实测记录，见《12》§4.5。

## 目录结构
```
<仓库根>/
├─ .config/dotnet-tools.json     # ★ 开发工具版本清单（rollForward=false，换机器 dotnet tool restore）
├─ tools/
│  ├─ gen-entities.sh            # ★ 重新生成实体（锁定落点与生成器版本，见《08》§5.4）
│  └─ release.sh                 # 发布打包
└─ src/
   ├─ NewLife.IQC/               # 主解决方案
   │  ├─ NewLife.IQC.sln              # 解决方案
   │  ├─ NewLife.IQC.Entities/        # 实体工程：生成物与手写区同处一目录，靠命名区分
   │  │  ├─ Model.xml                 # ★ 数据模型单一事实源，任何表/字段变更先改这里
   │  │  ├─ *.cs / *.Biz.cs           # xcode 生成的实体（勿手改）
   │  │  ├─ Model.htm                 # 自动生成的数据字典
   │  │  ├─ Audit/                    # ★ 审计字段填充层：AuditUser / AuditContext / AuditStamp + {Entity}.Audit.cs
   │  │  ├─ Fields/                   # ★ 字段句柄别名 Col（仅单元测试断言用，见《05》§1.1）
   │  │  ├─ Queries/                  # ★ 数据层查询 Finder（Services/Web 拼条件的唯一入口，见《05》§1.1）
   │  │  └─ State/                    # 启停默认值兜底（EnableStamp / EntityDefaults）
   │  ├─ NewLife.IQC.Contracts/       # ★ 对外接口契约（零依赖纯 POCO）：服务端与取数代理共用同一份定义
   │  │  ├─ ReceiptContracts.cs       #   收货链路 API-00/05/07：ReceiptSyncItem / Line / Page、ReceiptCancelRequest
   │  │  ├─ MasterDataContracts.cs    #   主数据 API-02/03/08/09：SupplierSyncItem、ItemMasterSyncItem、分页返回
   │  │  ├─ SyncResults.cs            #   响应体：ReceiptGenResult / MasterDataSyncResult / SyncItemResult
   │  │  └─ ApiError.cs               #   统一错误响应体
   │  └─ NewLife.IQC.Web/             # Web 工程（入口 + Cube 后台）
   │     ├─ Program.cs
   │     ├─ Areas/Basics/             # ★ Cube 后台「基础数据」区：BasicsArea + Controllers/ 下 7 个 EntityController<T>
   │     │                            #   命名空间须满足 <区域类命名空间>.Controllers，且控制器打 [BasicsArea]（见《06》§10.2）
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

> 📖 **前后端一起启动的完整步骤、端口约定、自检命令与排错清单见《[08-本地开发与调试指南](Doc/08-本地开发与调试指南.md)》；上线步骤、环境变量、密钥轮换与验收见《[12-生产部署清单](Doc/12-生产部署清单.md)》。**

> 📖 **所有业务表（26 张，含接口/发送日志）的创建人/创建时间/最后更新人/最后更新时间等 8 个字段是统一规范，业务代码不要手写；这些列在数据库层面已 `NOT NULL` + `DEFAULT`，绕过实体层的写入也不会留空；另有统一启停标志 `Enable`（26 表，停用而非删除）、3 个通用标志字段（`SortCode`/`Deleted`/`Enabled`，与 `Enable` 独立不联动）+ 物理表名统一 `IQC_` 前缀（与魔方表区分，类名不变）。规则见《[09-业务表审计字段规范](Doc/09-业务表审计字段规范.md)》。**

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
  npm run test          # 基线 65 项；配置见 vitest.config.ts（复用 vite 的 alias 与 vue 插件）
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
- 本仓库后端严格遵循 NewLife Skill 规范（官方仓库：https://github.com/newlifex/newlife.skills），工作区技能集位于 `.workbuddy/skills/`（`newlife-global-standards` / `project-architecture` / `testing-strategy` / `code-review` / `xml-comment-enrichment` 等）。
- 数据模型以 `NewLife.IQC.Entities/Model.xml` 为唯一事实源，实体类一律由 `xcode -gen` 生成，禁止手工修改 `*.cs`。
- 设计文档位于 `Doc/`（`01` 需求规格、`02` 系统架构、`03` 数据模型、`04` 页面结构、`05` 应用服务层、`06` Web API 实现、`07` 开发进度与缺口清单、`08` 本地开发与调试、`09` 审计字段规范、`10` 竞品分析、`11` 外部系统对接、`12` 生产部署清单、`13` 分类模板与族复用、`14` 料号尺寸规格、`15` 生产上线执行清单、`16` Cube 官方 Issue 草稿、`17` 业务表关联关系图、`18` 几千米料检验维护提效、`19` 量具台账设计、`20` 业务表前端字段规范；增量迁移脚本 `Doc/sql/`。2026-12-04 瘦身：删除已全部落地的一次性审计/评审文档 05/06/09/16/22/23，同日连续重排为 01~20）。
- **标准文档名映射**：`development-conventions` 规定的标准文件名与本文档库的编号名对应如下。按 `newlife-global-standards` 第 3 条「文件/目录遵循项目现有约定」，保留编号命名，不做重命名；按标准名检索时按此表换算。

  | 技能标准名 | 本项目实际文件 |
  |---|---|
  | `Doc/需求文档.md` | `Doc/01-需求规格说明书.md` |
  | `Doc/功能清单.md` | `Doc/07-开发进度与缺口清单.md`（**进度唯一事实源**） |
  | `Doc/架构设计.md` | `Doc/02-系统架构与技术方案.md` + `Doc/03-数据模型设计.md` + `Doc/05-应用服务层设计.md` |
- **对外对接**：《[11-外部系统对接手册](Doc/11-外部系统对接手册（ERP-OA数据同步）.md)》—— 认证头、五个端点字段表、C# 客户端示例；取数代理的实现与部署见 `src/NewLife.IQC.SyncAgent/README.md`。
- **编译命令**：`cd src/NewLife.IQC && dotnet build NewLife.IQC.Web/NewLife.IQC.Web.csproj`
- **测试命令**：`cd src/NewLife.IQC && dotnet test NewLife.IQC.Tests/NewLife.IQC.Tests.csproj`
- **核心项目**：`src/NewLife.IQC/NewLife.IQC.Web`（API 宿主）、`src/NewLife.IQC/NewLife.IQC.Entities`（实体工程：Model.xml 单一事实源 + 生成实体 + 审计/启停手写扩展）、`src/NewLife.IQC/NewLife.IQC.Contracts`（对外接口契约，零依赖，服务端与取数代理共用）、`src/NewLife.IQC.Frontend`（Vue3 前端）、`src/NewLife.IQC.SyncAgent`（ERP 侧取数代理）。
