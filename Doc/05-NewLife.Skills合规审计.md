# NewLife.IQC 后端 · NewLife.Skills 规范合规审计

> 版本：v1.2（2026-11-30 修正断链引用；2026-11-16 补记：环境切换结论已被「全量默认 SQL Server」取代，本文作为历史审计基线保留）
> 审计时间：2026-08-08
> 审计对象：当前后端脚手架（当时已落地「开发=SQLite / 生产=SQL Server」环境切换并验证可运行；2026-11-16 起全量默认 SQL Server，本文作为历史基线保留）
> 规范基线：`C:\Users\Troy\WorkBuddy\NewLife.Skills.WorkBuddy` 下的 NewLife Skill 集
> 触发：用户要求「更新好代码后，重新看下 NewLife.Skills 规范，看看有哪些跑偏了」

---

## 一、审计范围与方法

对照以下 Skill 的硬约束，逐项核对了脚手架产物：

| Skill | 关键约束 | 核对方式 |
|---|---|---|
| `newlife-global-standards` | 命名 `_camel`/PascalCase、XML 注释、build-before-commit、单一事实源 | 读生成实体 + Program.cs |
| `xcode-conventions` | Model.xml 单一事实源、`[BindTable]/[BindColumn]`、显式主键、**布尔 IsXxx/HasXxx**、生成优先 | 读 Model.xml + 生成 `.cs` |
| `xcode-data-modeling` | Model.xml 结构、主键策略、索引、`xcode -gen` 流程 | 读 Model.xml |
| `cube-conventions` | 约定优于配置、`[DisplayName]`、Area 隔离、权限点 | 读 Program.cs + Cube 用法 |
| `cube-mvc-backend` | EntityController / 视图局部覆盖 / ConfigController | （脚手架阶段暂无定制，N/A） |
| `project-architecture` | 两层 vs 三层、充血模型、依赖方向 UI→Service→Entity | 读架构文档 + 代码结构 |
| `project-init` | 标准目录、README「AI 协作声明」、build/test 命令 | 读 README.md |
| `development-process` | 文档先行：需求→功能清单→架构 | 读 `Doc/` 01~04 |

**结论概览**：脚手架整体**高度合规**，本轮发现并已修复 **5 类跑偏**；另有 **3 项低优先级观察项**待后续迭代处理。

---

## 二、已修复的跑偏项（本轮改动）

### ① 布尔命名未遵循 `IsXxx/HasXxx`（xcode-conventions）
- **原状**：`InspectionOrder` 的「是否锁定」字段在 Model.xml 中名为 `Locked`。
- **规范**：xcode-conventions 明确要求「布尔用 `IsXxx`/`HasXxx`」。
- **修复**：改为 `IsLocked`，重新 `xcode -gen` 生成 19 个实体，`.cs`/`_Biz.cs` 同步更新。
- **复核**：Model.xml 全量布尔字段扫描结果 —— `IsActive / IsPrimary / IsDefault / IsApplicable / IncludeUpper / IncludeLower / IsKeyItem / ForbidConcession / IsLocked / IsNa` 已统一前缀规范（见第四节观察项①对 `ForbidConcession` 的说明）。**例外**：2026-11-18 统一新增的启停标志 `Enable` 属有意豁免，见第四节观察项④。

### ② 数据库连接硬编码 SQL Server，未做环境切换（newlife-global-standards 单一事实源 / 部署约定）
- **原状**：`appsettings.json` 仅写死 SQL Server 连接串，开发阶段无可用库。
- **规范**：用户明确要求「开发测试用 SQLite，最终部署 SQL Server」，且 newlife 提倡约定优于配置、单一事实源。
- **修复**：连接串单一来源收敛为 `ConnectionStrings:Default`，由 ASP.NET Core 环境切换覆盖：
  - `appsettings.Development.json` → `Data Source=App_Data/NewLife.IQC.db`（SQLite）
  - `appsettings.Production.json` → SQL Server（可用环境变量 `ConnectionStrings__Default` 覆盖）
  - **无任何代码分支**判断数据库类型，XCode 按连接串自动识别 `DatabaseType.SQLite` / `SqlServer`。
- **运行验证**：`ASPNETCORE_ENVIRONMENT=Development` 下 `DAL.Create("Default").DbType == SQLite`，实体表由 XCode 首次访问时自动建表。

> **2026-11-16 变更**：用户调整决策为「默认 MSSQL」，`appsettings.Development.json` 已改为 SQL Server；上述 SQLite 描述为当时历史状态，保留作为踩坑记录。

### ③ Cube 依赖注入缺失：ILog / ITracer 未注册（cube-conventions / newlife-global-standards）
- **原状**：`Program.cs` 未向 DI 注册 `ILog` 与 `ITracer`，运行时抛 `No service for type 'NewLife.Log.ITracer' has been registered`。
- **根因（重点）**：`AddCube()` 内部通过 `StarFactory.Tracer` 注册 `ITracer`，但本机未接入星尘(Star)服务，`StarFactory.Tracer == null`；MS DI 解析到 null 会被判定为「未注册」而抛异常；且 Cube 的 null 注册晚于用户注册、last-wins 覆盖。
- **修复**：
  - `builder.Services.AddSingleton<ILog>(XTrace.Log);` —— 满足 Cube 内部 `CubeFileStorage` 等服务的 `ILog` 依赖。
  - `builder.Services.AddSingleton<ITracer>(new DefaultTracer());` —— **必须放在 `AddCube()` 之后**，用非 null 实例覆盖 Cube 的 null 注册。
  - 注意：`DefaultTracer.Instance` 在未接入 Star 时为 null，故必须 `new DefaultTracer()` 显式构造（已在代码注释固化该坑）。

### ④ 缺少 `AddControllersWithViews()`（cube-conventions）
- **原状**：`UseCube()` 内部 `MapControllerRoute` 依赖 MVC 服务，缺失时启动报 `Unable to find the required services... AddControllers`。
- **修复**：在 `AddCube()` **之前** 调用 `builder.Services.AddControllersWithViews();`（约定顺序已写入代码注释）。

### ⑤ README 与运行文档未反映环境切换（project-init）
- **原状**：README 写「SQL Server 数据库」，未说明开发用 SQLite，且无本地运行命令。
- **修复**：README 增补「数据库（按环境切换）」、`App_Data/` 目录说明、`本地运行` 章节（Development→SQLite / Production→SQL Server）、`AI 协作声明` 已含本机 Skill 路径。

### ⑥ 流程缺口：脚手架「能编译但从未真正跑起来」
- **原状**：此前仅 `dotnet build` 通过，未实际启动验证。
- **修复**：补齐以上 DI/路由/DB 配置后，已实际 `dotnet run`（Development）验证：监听 `http://localhost:5000`、`Application started`、**0 错误**；Cube 自带库（`Membership.db`/`Log.db`）与种子数据初始化成功。

---

## 三、当前已合规项（确认未跑偏）

1. **实体命名与字段**：类型/公共成员 PascalCase，私有字段 `_camel`（如 `_Id`、`_IsLocked`），局部变量 camel —— 见 `InspectionOrder.cs` 生成代码。
2. **ORM 映射**：所有实体均带 `[BindTable]` + 逐字段 `[BindColumn]`，主键策略显式声明（自增 `Identity` 或自然键 `PrimaryKey`）。
3. **XML 注释**：生成实体的公共属性、查询方法、`_`/`__` 字段快捷类均有 `/// <summary>`；Cube 后台中文显示名由 XML 注释/`DisplayName` 驱动，无硬编码。
4. **生成优先（单一事实源）**：`Model.xml` 为唯一事实源，**手工零改动**生成文件；为绕开 `xcodetool 11.25` 误带的 `using System.Web`（.NET FX 专有），新增 `SystemWebCompat.cs` 空命名空间垫片，**不破坏**「Model.xml → xcode -gen → *.cs」流程。
5. **文档先行**：`Doc/` 已落地 01 需求、02 架构、03 数据模型、04 页面设计；架构文档 §9 已声明「严格遵循 NewLife.Skills」。
6. **架构分层方向**：计划采用「UI → Service（ReceiptService / InspectionJudger）→ Entity」三层；跨实体事务与判定逻辑归入 Service，充血行为放实体 —— 与 `project-architecture` 一致。
7. **防御性注释**：`Program.cs` 在 ITracer/AddCube 边界、SQLite 目录预建处均写明前提与后果。

---

## 四、观察项 / 低优先级建议（非阻塞）

### ① `ForbidConcession` 布尔前缀不符合 `IsXxx/HasXxx`
- 位置：`InspectPlanLine` / `InspectOrderItem` 的「禁止让步接收」字段。
- 现状：`ForbidConcession` 语义清晰，但严格按 xcode-conventions 应统一为 `IsForbidConcession` 或 `ConcessionForbidden`。
- 建议：下一轮数据模型微调时一并改名并重生成（低优先级，不影响运行）。
- 补充：`IncludeUpper/IncludeLower` 用 `Include` 前缀同理非 `Is/Has`，但「边界含/不含」语义以 Include 表达更自然，可保留或按需统一。

### ② 表间关系未声明 XCode `<Relation>`
- 现状：`PlanId / OrderId / ItemId / ReceiptId` 等外键以**普通列**存在，未配 `<Relation>`。
- 影响：实体无导航属性（如 `InspectionOrder.ReceiptLine`），跨表查询需手写条件。
- 背景：曾因 `xcode` 生成器 `<Relations>` 包裹内只认单个 `<Relation>` 的坑而暂未配置（已在 MEMORY 记录）。
- 建议：待生成器升级或采用分散 `<Relation>` 写法后补回，提升查询表达力；当前不影响功能与编译。

### ③ 多目标兼容性（newlife-global-standards）
- 现状：工程仅 `net8`，未覆盖 `.NET Framework / netstandard` 三目标。
- 评估：本项目为**公司内网私有化部署**，net8 单目标合理；唯一的 FX 专有 API（`System.Web`）已被 `SystemWebCompat` 垫片吸收。
- 建议：保持现状即可；若未来需被 FX 旧系统集成再考虑多目标。

### ④ 启停标志统一命名为 `Enable`（**有意豁免** `IsXxx` 规则，勿再"修正"）
- 位置：19 张业务表的通用状态字段，规范见《03-数据模型设计》§1.2。
- 现状：与第二节①的修复方向相反——按 `IsXxx/HasXxx` 规则应叫 `IsEnabled`，但最终定为 `Enable`。
- 理由：① 与魔方内置实体（`OAuthApp` / `User` / `Menu` / `AppModule` …）的 `Enable` 同名，跨「业务表 / 框架表」无需做名字映射；② 后台维护页、通用列表、导出等公共逻辑可复用同一套字段约定；③ 该字段是全表统一的横切标志，不是某张表的业务语义字段，风格上向框架靠拢比向单表靠拢更划算。
- **对后续审计的提醒**：本条是显式决策，不是遗漏。再跑 xcode-conventions 检查时会报 `Enable` 不符合 `IsXxx`，**请勿据此改名**；若要改，必须同步 19 张表 + 3 张表的 `IsActive` 合并迁移 + 全部 DTO/前端，属独立议题。

---

## 五、结论

- **跑偏已修复**：布尔命名（`Locked`→`IsLocked`）、DB 环境切换（SQLite dev / SQL Server prod，零代码分支）、Cube 的 `ILog`/`ITracer` DI 注册、`AddControllersWithViews` 顺序、README 文档 —— 六项均已落地并**以实际运行验证**（Development 监听 5000、SQLite 自动建表、0 错误）。
- **合规扎实**：实体命名/XML 注释/ORM 特性/生成优先/文档先行/分层方向均符合 NewLife.Skills 硬约束。
- **待迭代**：3 项低优先级观察（`ForbidConcession` 命名、`<Relation>` 缺失、单目标）留待后续功能开发时顺手处理，不阻塞当前进度。
- **下一步建议**：进入前端 Vue3 初始化 + 后端 `ReceiptService`/`InspectionJudger` Service 层落地（已在架构文档规划）。

*文档 05 v1.2 结束。本文为历史审计基线；当前合规结论见 `Doc/12-开发进度与缺口清单.md` 与 `Doc/22-NewLife.Skills开发合规复审.md`。*
