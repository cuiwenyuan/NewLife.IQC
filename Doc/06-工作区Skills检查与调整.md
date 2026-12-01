# 工作区 Skills 检查与调整报告

> 版本：v1.2（2026-11-30 加强历史基线标注）
> **历史快照警告**：本文记录的是 2026-08 脚手架阶段状态；测试数 7/7、开发库 SQLite、表名=类名、19 张表、“下一阶段 Service 层”等均已失效。当前结论以 `Doc/12-开发进度与缺口清单.md` v1.72 与 `Doc/22-NewLife.Skills开发合规复审.md` v1.0 为准。
> 2026-11-16 补记：文中「开发=SQLite」为当时结论，现已全量默认 SQL Server。

- **日期**：2026-08（本轮）
- **依据**：本工作区 `.workbuddy/skills/` 下的 NewLife Skill 子集
  `code-review` / `newlife-global-standards` / `xml-comment-enrichment` / `testing-strategy` /
  `project-architecture` / `development-conventions` / `development-process` / `project-init` 等。
- **检查对象**：`src/NewLife.IQC/` 下全部手写/生成代码与配置
  （`NewLife.IQC.Web/Program.cs`、`NewLife.IQC.Entities/*.cs`、`appsettings*.json`、新增 `NewLife.IQC.Tests/*`）。
- **配套文档**：`Doc/05-NewLife.Skills合规审计.md`（机器级完整集审计）基础上，本轮按**工作区本地 Skills** 复检并补齐缺口。

---

## 1. 检查结论速览

| 维度 | 结果 |
|------|------|
| `dotnet build NewLife.IQC.sln` | **0 警告 / 0 错误** |
| `dotnet test NewLife.IQC.Tests` | **7/7 通过** |
| 命名 / 类型 / 风格（`newlife-global-standards`） | 合规 |
| 公共成员 XML 注释（`xml-comment-enrichment`） | 合规（生成实体含完整 `<summary>`） |
| 单一事实源（`Model.xml`） | 合规（未手改 `*.cs`，仅 `SystemWebCompat` 垫片） |
| 分层方向（`project-architecture`） | 合规（UI→Service→Entity，当前脚手架无反向依赖） |
| 测试策略（`testing-strategy`） | **本轮补齐**：新增 xUnit 测试工程 |
| 文档先行（`development-conventions`） | 合规（`Doc/01`~`04` 已就绪） |

---

## 2. 调整项（按 code-review 分级）

### 2.1 阻塞级 — 已修复

#### B1. 测试工程 XCode API 误用（导致编译/运行失败）
文件：`src/NewLife.IQC/NewLife.IQC.Tests/EntityCrudTests.cs`、`EntityModelTests.cs`

| 位置 | 原写法（错误） | 修正 | 依据 |
|------|------|------|------|
| `EntityCrudTests.cs:23` | `DAL.SetConnStr("Default", …, DatabaseType.SQLite)` | `DAL.AddConnStr("Default", …, null, null)` + `Supplier.Meta.Table.ConnName = "Default";` | `XCode.xml`：`DAL` 无 `SetConnStr`；`AddConnStr(string,string,Type,string)` 第三参为 `System.Type`（**SQLite 提供程序类型为 internal，不可 `typeof`**），故传 `null` 由连接串自动识别，并显式设置全局连接名 |
| `EntityCrudTests.cs:35` | `Supplier.Find(_.SupplierCode == code)` | `Supplier.Find(Supplier._.SupplierCode == code)` | `_` 静态字段别名作用域限于实体类内部，测试命名空间需用 `Supplier._` 限定 |
| `EntityModelTests.cs:21/30/31` | `Meta.Fields["IsLocked"]`（字符串索引） | `Meta.Table.FindByName("IsLocked")` | `Meta.Fields` 是**序号（int）索引器**，按名取字段须用 `Meta.Table.FindByName`（返回 `FieldItem`，含 `.Name`/`.PrimaryKey`） |

> 根因补充：实体 `[BindTable(ConnName="")]` 表示“使用默认连接名”。测试宿主无 `appsettings`，默认连接名为 `null`，`Find` 经 `SingleCache`（`EntitySession.Default`）取到 `null` 而抛 `connName` 空异常。
> 按 `XCode.Configuration.TableItem.ConnName` 备注“可在启动时修改用于全局分表分库”，显式 `Supplier.Meta.Table.ConnName = "Default"`（全局）覆盖之；并保留 `Meta.ConnName`（线程级）以覆盖 `Insert` 直连路径。

#### B2. 配置契约测试路径与断言错误
文件：`src/NewLife.IQC/NewLife.IQC.Tests/ConfigSwitchTests.cs`

- `WebProjectDir()` 原相对路径少算两级（`bin\NewLife.IQC.Web`），修正为从测试输出 `net8.0\` 向上 **4 级** 再进入 `NewLife.IQC.Web`。
- `ReadConnString("")` 原拼接为 `appsettings..json`（双点），修正：空环境名 → `appsettings.json`，否则 `appsettings.{env}.json`。
- 开发环境断言原检查字面 `"sqlite"`，但 `appsettings.Development.json` 连接串为 `Data Source=App_Data/NewLife.IQC.db`（不含 "sqlite" 字面）。改为：**含 `App_Data` 且不含 `initial catalog`**（文件型 SQLite 的正向+反向契约）。

### 2.2 建议级 — 已修复

#### S1. 清理未使用 using（`code-review` / `newlife-global-standards` 清洁度）
文件：`src/NewLife.IQC/NewLife.IQC.Web/Program.cs`
- 移除未使用的 `using System;`（唯一手写后端文件，编译期冗余即清理，避免后续误用）。

#### S2. 补齐测试工程，闭环 `testing-strategy` 与 README 缺口
- 新增 `NewLife.IQC.Tests/` 工程（xUnit 2.9.2 + `Microsoft.NET.Test.Sdk` 17.11.1 + `Microsoft.Data.Sqlite` 8.0.11），复用 `NewLife.IQC.Entities/*.cs` 与 `SystemWebCompat.cs`（与 Web 同单一事实源模式）。
- 三类测试（7 用例）：
  1. `EntityModelTests` — 实体元数据约定（表名=类名、主键、IsXxx 命名），纯反射不触库（**单元测试**）。
  2. `ConfigSwitchTests` — 环境连接串契约（当时为「开发=SQLite / 生产=SQL Server」；2026-11-16 起开发/生产均为 SQL Server，SQLite 仅用于单测临时隔离库）（**配置级契约测试**）。
  3. `EntityCrudTests` — SQLite 文件库下 `Supplier` 插入并经主键回查（**集成测试**，验证 XCode 实体映射与自动建表）。
- 更新 `README.md` 的「测试命令：待补充」→ 给出 `dotnet test` 命令与覆盖范围。

### 2.3 可选级 — 已确认合规（无需改动）

- **命名/类型/风格**（`newlife-global-standards`）：实体类名 PascalCase、私有字段 `_camel`、局部 camel；`Avoid var` 仅用于复杂表达式掩盖关键类型处（如 `Program.cs` 的 `var environmentName` 为简单本地变量，可接受）。
- **XML 注释**（`xml-comment-enrichment`）：生成实体公共成员含完整 `<summary>`（抽查 `ChangeLog.cs` 34 处、`ApiLog.cs` 34 处）；`dotnet build` 无 CS1591。
- **单一事实源**：`NewLife.IQC.Entities/Model.xml` 为唯一事实源，实体由 `xcode -gen` 生成；`SystemWebCompat.cs` 仅作 `System.Web` 命名空间垫片，未手改任何生成文件。
- **分层方向**（`project-architecture`）：当前为脚手架阶段，依赖方向 UI→Service→Entity，无反向引用；Service 层（`ReceiptService`/`SamplingService`/`InspectionJudger` 等）按 `Doc/02` 规划在核心模块阶段落地。
- **防御性注释**（`newlife-global-standards`）：`Program.cs` 对 `AddControllersWithViews` 须在 `AddCube` 前、`DefaultTracer` 须在 `AddCube` 后、`App_Data` 仅 Dev/Test 预建等易错点均有注释说明前提与后果。

---

## 3. 验证结果（历史快照，已失效）

```bash
cd src/NewLife.IQC
dotnet build NewLife.IQC.sln
# -> 0 个警告  0 个错误

dotnet test NewLife.IQC.Tests/NewLife.IQC.Tests.csproj
# -> 失败: 0，通过: 7，已跳过: 0，总计: 7
```

测试明细：
- `InspectionOrder_TableName_MatchesClass` ✅
- `InspectionOrder_HasIsLockedField` ✅
- `Supplier_PrimaryKey_IsSupplierCode` ✅
- `Dev_ShouldUseSqlite` ✅
- `Prod_ShouldUseSqlServer` ✅
- `Base_DefaultsToSqlServer` ✅
- `Supplier_SqliteInsertAndFind` ✅

---

## 4. 本轮沉淀的 XCode 12 关键 API 事实（供后续复用）

| 事实 | 正确用法 |
|------|----------|
| `DAL` 无 `SetConnStr` | 用 `DAL.AddConnStr(name, connStr, type, provider)` |
| `SQLite` 提供程序类型为 `internal` | 代码内不可 `typeof(SQLite)`；传 `provider` 名（或 `null` 由连接串自动识别），与 `appsettings` 行为一致 |
| `Meta.Fields` 是序号索引器 | 按名取字段用 `Meta.Table.FindByName("X")` → `FieldItem`（`.Name`/`.PrimaryKey`） |
| `Meta.TableName` 为 `string` | 直接 `Entity.Meta.TableName` |
| 空 `ConnName` 实体需默认连接名 | 测试/脚本宿主无 `appsettings` 时，设 `Entity.Meta.Table.ConnName = "Default"`（全局）或 `Meta.ConnName`（线程级） |

---

## 5. 后续建议（历史快照，均已落地或改判）

- `implementation-audit` / `dev-loop` / `doc-sync` / `doc-writer` 在本阶段价值有限（仅为脚手架 + 测试），待 Service 层代码落地后按这些 Skill 做实现审计与文档同步。
- `project-architecture` 规划的 Service 层（`ReceiptService`/`SamplingService`/`InspectionJudger`/`ReportService`/`FileService`）为下一阶段核心交付，须继续遵循“UI→Service→Entity”依赖方向、实体充血行为就近、跨实体/外部调用入 Service。
- 生产 SQL Server 表自动创建（XCode 自动迁移）尚未在真实 SQL Server 实例验证，待可连通实例后补一轮集成验证。

*文档 06 v1.2 结束。本文为历史快照，当前结论见《12》v1.72 与《22》v1.0。*
