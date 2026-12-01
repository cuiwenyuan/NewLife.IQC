# 22 · NewLife.Skills 开发合规复审

> 版本：v1.4 ｜ 日期：2026-12-01（v1.4：**用户拍板后的决策落地**——S2 选 (a)：24 个构造函数各补 `<summary>` 并打开实体工程 `GenerateDocumentationFile`，顺带修掉生成一次后由人维护的 `InspectionOrder.Biz.cs` 里 2 处缺 `<param>`（CS1573）与 2 处 `cref` 歧义（CS0419），实体工程 0 警告；S5：`TestDb.Cleanup` 带 5×40ms 退避重试，替换 28 个文件 159 处清理调用，**连跑 3 次全量 366/366、零 IOException**。v1.3：第三轮复审，审计对象推进到提交 `2b15891`「查询条件下沉实体工程 Finder」。本轮**无阻塞项**，新增 4 项建议级 + 5 项可选级，其中 3 项当场修复；并**订正上一轮的一处误判**——「24 个 partial 构造补 `<summary>` ✅」实测并不成立，`<summary>` 写在类上、构造函数本身仍缺注释，开文档生成后报 48 条 CS1591。v1.2：契约单一事实源闭环）
> 审计对象：`NewLife.IQC` 工作区 HEAD `2b15891` + 本轮未提交改动（《22》《12》报告、README、`Entities/`、`Tests/TestDb.cs` 及 28 个测试文件）
> 规范基线：`.workbuddy/skills/` 下 12 个 Skill；本轮**实读** `newlife-global-standards`（硬约束 1–7）/ `code-review`（审查清单）/ `development-conventions`（文档先行与命名）
> 结论：**无阻塞项，且复审发现的问题已大幅闭环。** 当前代码实测构建 0 警告 0 错误、后端 **366/366（连跑 3 次）**、前端 **59/59**。新代码在命名、XML 注释完整度、自研理由说明三方面均达标并有实测证据；S2（文档生成）与 S5（测试清理偶发）已按用户拍板处理，仅剩 S1 状态词汇表跨层重复、S4 工作台全量拉取两项排期。

---

## 一、结论速览

| 维度 | 结论 | 依据（本轮实测） |
|---|---|---|
| `newlife-global-standards` #3 命名/类型/风格 | ✅ 符合 | 新增 `Finder`/`Col` 嵌套静态类 PascalCase；`public static Field Xxx => _.Xxx` 优先具体类型；`var` 仅用于 RHS 已明示的简单 `new` |
| #6 + `xml-comment-enrichment` 注释 | ✅ 符合（v1.4 门禁化） | 实体工程已打开 `GenerateDocumentationFile`，CS1591 生效；24 个构造函数补 `<summary>` 后全工程 0 警告。`Queries/`、`Fields/` 两个新文件 0 条 CS1591，14 个 `Finder` 方法 + 13 个 `Col` 属性注释齐全 |
| #4 防御性注释 | ✅ 符合 | 区间右开（`AddDays(1)`）、批量 `IN` 空集合短路（`IN ()` 是语法错误）、跨进程水位不读缓存，三处均写明前提与后果 |
| #5 内置工具优先 | ✅ 符合 | `Finder` 属自研，但按「确需自研时注明理由」在文件头写明 5 条：为何不用基类 LINQ、为何不用生成方法、为何不叫 `Query` |
| `project-architecture` 分层方向 | ✅ 符合 | `Web → Services → Entities` 无反向引用；条件组装下沉后 `Entities` 仍未出向引用任何工程 |
| #7 单一事实源 | 🟡 部分符合 | 契约仍单一；但**状态字面量跨层重复**（实体层 + Services 常量/字面量并存），见 S1 |
| `testing-strategy` | ✅ 符合（v1.4 修复） | 366 项覆盖充分、新逻辑有 5 项定向断言；清理阶段偶发失败已由 `TestDb.Cleanup` 退避重试消除，连跑 3 次全量均 366/366、零 IOException |
| `development-conventions` 文档先行/命名 | ✅ 符合（本轮补） | 标准名与编号名映射缺失，已在 README 补表；按 #3「遵循项目现有约定」保留编号命名 |
| `doc-sync` | ✅ 符合（本轮补） | README 目录树补 `Fields/`、`Queries/`；《07》§1.1、《08》§12.7、《13》§5.4、《12》v1.84 与代码一致 |
| #6 提交前 build/test 门禁 | ✅ 符合 | 本轮实测：`--no-incremental` 全量构建 0 警告；后端**连跑 3 次 366/366**、前端 59/59、`gen-entities.sh --check` 通过，均非「预计通过」 |

---

## 二、阻塞级（提交前必须处理）

**无。**

上一轮的 B1（改动未构建验证 + SDK 无锁定）已实质闭环：`global.json` 固定 `8.0.424`，且本轮在真实环境跑通 `dotnet build --no-incremental`（0 警告 0 错误）与 `dotnet test`（366/366）、前端 `vitest`（59/59）。

---

## 三、建议级（应排期处理）

### S1. 状态字面量跨层重复（本轮改动放大了既有问题）

- **证据**：`Entities/Queries/EntityQueries.cs` 内直接用字面量——`:52,60` `"Voided"`、`:58` `"Reject"`、`:65` `"Completed"`、`:229` `"Success"`、`:247` `"Published"`；而 Services 侧同一词汇另有定义：`PlanBindingService.cs:39 StatusPublished="Published"`、`DispositionService.cs:24 DispReject="Reject"`、`StatisticsService.cs:43 DispositionReject="Reject"`。且 Services 内部本身就大量用字面量（`DispositionService.cs:89 "Completed"`、`ReceiptService.cs:295 "Voided"`、`RecheckService.cs:53,60,91 "Voided"`）。
- **性质**：不是本轮新引入，但本轮把同一批字面量**又下沉了一层**——而下层（Entities）无法反向引用上层（Services）的常量，等于固化了两份事实源。违反 `newlife-global-standards` #7。
- **风险**：改状态词（例如把 `Voided` 改成 `Cancelled`）时，Services 改了、`Finder` 没改，查询条件静默失配——统计/工作台数字会错且不报错，与 §1.1 里放弃 LINQ 的理由是同一类风险。
- **建议**：在 `Entities/State/`（已是既有手写区）新增 `IqcStatus`/`OrderStatus` 静态类作为唯一词汇表，`Finder` 与 Services 常量改为引用它；Services 现有字面量按模块逐步收敛，不要求一次改完。

### S2. 实体工程关闭文档生成，`Finder`/`Col` 注释不随产物输出

- **证据**：`Entities.csproj` 为 `GenerateDocumentationFile=false`（`Contracts`/`Services`/`SyncAgent` 均为 `true`）。注释在源码里齐全，但 `dotnet build` 不产 `.xml`，下游工程也没有 IntelliSense 文档。
- **实测成本**：临时开启后全工程仅 `State/EntityDefaults.cs` 报 **48 条 CS1591 = 24 个构造函数 × 2**（MSBuild 每条打两遍，与「告警计数去重」同一口径）。
- **同时订正上一轮结论**：v1.1 记「可选项 EntityDefaults 注释 ✅ 已处理（24 个 partial 构造补 `<summary>`）」**不成立**——`<summary>` 写在**类**上，构造函数本身仍无注释，所以 CS1591 照报。
- **建议**：两种取法，二选一，别拖着：
  - **(a) 开闸**：补 24 条构造函数 `<summary>`（每类由单行拆成 4 行，约 +96 行样板）→ 打开 `GenerateDocumentationFile` → 后续新增公共 API 自动有门禁；
  - **(b) 明确豁免**：维持关闭，但在本文件与 `Entities.csproj` 注释里写清「实体工程公有 API 注释不入产物，理由：生成物体积 + 24 个样板构造噪声」。

- **【v1.4 已处理，用户选 (a)】**：`State/EntityDefaults.cs` 的 24 个类改为「类摘要 + 构造摘要 + 构造体」三段式，`Entities.csproj` 打开 `GenerateDocumentationFile=true`（`NoWarn` 注释同步订正，CS1591 不抑制）。开闸后**又暴露两类既有文档缺陷**，均已修：
  - `InspectionOrder.Biz.cs` 的 `Search` / `SearchForExport` 后来新增了 `productionBatchNo` 形参却没补 `<param>` → **CS1573** 2 条（去重后 2 处，按 MSBuild 双写打 4 条）；
  - 同文件两处 `<see cref="Search"/>` 因生成器另有 `Search(..., PageParameter)` 重载而歧义 → **CS0419** 2 条，改为 `<c>Search</c>`。
  - 该文件是 XCode「生成一次、之后由人维护」的业务区（实测重新生成后编辑仍在），故直接手改合法；同时给 `gen-entities.sh` 的漂移过滤加 `*.Biz.cs) continue`，避免下次又误报。
  - 结果：实体工程 `--no-incremental` **0 警告 0 错误**，且注释 XML 现在随产物输出。

### S3. 标准文档名与编号名缺映射（本轮已修）

- **证据**：`development-conventions` 要求 `Doc/需求文档.md`、`Doc/功能清单.md`、`Doc/架构设计.md`；本项目用 `01-需求规格说明书`、`12-开发进度与缺口清单`、`02/03/07`。
- **处理**：按 `newlife-global-standards` #3「文件/目录遵循项目现有约定，不另起炉灶」，**不重命名**；本轮在 README「AI 协作声明」补标准名→实际文件映射表，兼顾自动化工具与新人检索。

### S4. `CountUnsentReport` 全量拉取后在内存求差集

- **证据**：`WorkbenchService.CountUnsentReport()` 先 `InspectionOrder.Finder.FindAllCompleted()` 取**全部**已完成单，再 `SendLog.Finder.FindAllSucceeded()` 取**全部**成功日志，最后在内存里算差集。
- **性质**：搬迁前后行为一致（本轮刻意不改语义），属既有实现。但工作台是登录首屏，数据量上去后是线性放大。
- **建议**：改为库侧 `NOT EXISTS`（或先按单号批量查 `SendLog`），同理 `FindAllCompleted` 可加时间窗。改造时需保持「失败记录不算已发送」的既有口径。

### S5. 测试清理阶段偶发失败，影响 CI 可信度

- **证据**：`SupplierContactServiceTests.Delete_LastContact_Warns:250` 等用例在 `finally` 里 `File.Delete(dbPath)`，偶发 `IOException: The process cannot access the file ... because it is being used by another process`。**本轮累计实测：单跑该用例 3 次中 1 次失败；全量 7 次中 4 次出现该失败**（失败例在不同轮次还会漂移到其他同模式用例，如 `ReceiptServiceTests`）。`%TEMP%` 已堆积 **4720** 个 `IQC_*.db`。失败点在**清理**而非断言——同一批代码在其他轮次可 366/366 全绿。
- **性质**：非本轮引入；`TestDb` 已设 `Pooling=false`，但句柄释放与杀毒/索引扫描仍会竞争。
- **建议**：`TestDb` 增加带退避重试的 `Cleanup(dbPath)`，并把 27 个文件 **154 处** `if (File.Exists(dbPath)) File.Delete(dbPath);` 替换为它。改动机械、可独立成一次提交，别和业务改动混。
- **【v1.4 已处理，用户答「要」】**：`TestDb.Cleanup(String dbPath)` 落地：5 次 × 40ms 退避重试（总上限 200ms），捕获 `IOException` / `UnauthorizedAccessException`；**全部失败则放弃删除、不抛异常**——每个用例的库名是唯一 GUID，残留文件不影响后续用例，与其让测试假红不如留给系统回收。替换时用精确字面匹配（非正则），实际命中 **28 个文件 159 处**（比预估多 1 文件 5 处，是本轮新增的 `EntityFinderTests`），残留检查为 0。验证：`--no-incremental` 0 警告 + **连跑 3 次全量 366/366、零 IOException**（此前 7 次里 4 次命中）。
- **遗留**：`%TEMP%` 里已堆积的约 4720 个 `IQC_*.db` 属历史残留，本轮未做清理（个人目录删除需另行确认）；新用例不再新增失败残留。

---

## 四、可选级

1. **同名方法不同缓存语义**：`DefectRecord.Finder.FindAllByOrderId` 与生成器 `DefectRecord.FindAllByOrderId` 同名，前者查库、后者先命中实体缓存。已在 `EntityQueries.cs` 内用 `<remarks>` 逐条标注，但读者仍易混；如需进一步降噪，可给 `Finder` 版本加 `FromDb` 后缀。
2. **`EntityFinderTests.SeedOrderItems` 返回值未被使用**：两处调用均忽略返回的 `IList`，可改为 `void` 减少误导（也可保留作为后续断言入口）。
3. **`EntityFieldsTests.Scan` 的工程列表硬编码** 3 个工程名，将来新增工程不会被扫描；可改为扫描解决方案下全部 `NewLife.IQC.*` 目录（排除 `bin/obj`）。
4. **`Fields/EntityFields.cs` 的两个未使用 using**（`XCode`、`XCode.DataAccessLayer`）：**本轮已删除**，删除后 `Entities` 仍 0 警告 0 错误。
5. **`EntityDefaults.cs` 的 24 个构造函数注释缺口**：见 S2，与「是否开文档生成」联动决策。

---

## 五、已合规证据（本轮新证据，非沿用旧结论）

### 构建与测试（真实执行）

- `dotnet build src/NewLife.IQC/NewLife.IQC.sln --no-incremental` → **0 警告 0 错误**
- `dotnet test` → **366/366，连跑 3 次**（此前 7 次全量里 4 次命中 teardown 偶发，已由 S5 修复；修复后零 IOException）
- `src/NewLife.IQC.Frontend` `npx vitest run` → **6 文件 / 59 项全通过**
- `bash tools/gen-entities.sh --check` → **通过**（生成物与 Model.xml 一致）

### 注释完整度（实测而非目测）

- 复审时先以 `-p:GenerateDocumentationFile=true` 临时重编译取证：按文件统计 CS1591，唯一缺口是 `State/EntityDefaults.cs`（48 条 = 24 × 2）；**本轮新增的 `Queries/`、`Fields/` 两个文件均为 0 条**，说明公共成员注释齐全。v1.4 已把该开关固化进 csproj 并补齐 24 条构造注释，全工程 0 警告。

### 自研理由（`newlife-global-standards` #5 要求「确需自研时注明理由」）

`EntityQueries.cs` 文件头写明 5 条，且每条都有可验证依据：

1. 不用基类 `Entity<T>.Query`（IQueryable）：反编译 `XCode.Linq.LinqExpressionVisitor` 确认只支持 `= <> > >= < <=`、`AndAlso/OrElse/Not`、字段上的 `Contains/StartsWith/EndsWith`；
2. 更关键的是**翻不出来时静默丢条件**（`TranslateBinary` 取不到字段返回 null，`TranslateLogical` 遇单边 null 直接返回另一侧）——与 S1 属同类风险，故坚持显式拼 `WhereExpression`；
3. 不用生成器 `FindAllByXxx`：它在 `Meta.Session.Count < MaxCacheCount` 时读 `Meta.Cache`，而 `SysParam` 水位由 SyncAgent 另进程写入；
4. 类名不叫 `Query`：遮蔽基类 `IQueryable Query`（CS0108）；
5. 手写区不被生成器覆盖（`gen-entities.sh` 的 `--check` 已跳过子目录与 `*.csproj`）。

### 配置与版本

- 6 个工程 `Version`/`AssemblyVersion`/`FileVersion` 统一 `1.0.2026.1201`；
- `CS1591` 抑制项已从全部 csproj 移除（grep 仅命中注释文字）；
- `global.json` 固定 SDK `8.0.424`。

---

## 六、整改路线图

1. **v1.3 已完成**：README 补标准名映射与 `Fields/`、`Queries/` 目录；删除 `EntityFields.cs` 未使用 using；订正上一轮 EntityDefaults 注释误判（写入 S2）。
2. **v1.4 已完成（用户拍板）**：S2 选 (a) —— 24 个构造补 `<summary>` + 实体工程开文档生成，连带修 CS1573/CS0419；S5 —— `TestDb.Cleanup` 退避重试 + 159 处替换，连跑 3 次 366/366。
3. **下一次迭代**：S1 状态词汇表下沉（先建 `Entities/State/IqcStatus`，再逐模块收敛 Services 常量与字面量）。
4. **数据量上来之前**：S4 工作台改库侧差集。

---

## 七、本轮处理闭环（v1.3 → v1.4）

| 复审项 | 状态 | 落地位置 |
|---|---|---|
| 阻塞项 | ✅ 无 | 构建/测试均为实测通过 |
| S3 标准文档名映射 | ✅ 已处理 | README「AI 协作声明」新增映射表（保留编号命名，援引 #3） |
| 可选 4 未使用 using | ✅ 已处理 | `Entities/Fields/EntityFields.cs` 删除 `using XCode;`、`using XCode.DataAccessLayer;`，重编译 0 警告 |
| doc-sync：目录树缺新目录 | ✅ 已处理 | README 目录结构补 `Fields/`（测试句柄）、`Queries/`（数据层查询） |
| 上一轮「EntityDefaults 构造补 summary ✅」 | ✅ v1.4 真正处理 | 24 个构造各补 `<summary>`，`Entities.csproj` 开文档生成，实测 0 警告 |
| S1 状态字面量跨层重复 | 🟡 待排期 | 本轮只记录，不动代码（涉及 Services + Entities 两侧，避免与复审混提交） |
| S2 实体工程文档生成 | ✅ 已处理（用户选 a） | 开闸 + 24 构造注释 + 修 `InspectionOrder.Biz.cs` 的 CS1573/CS0419；`gen-entities.sh` 加 `*.Biz.cs` 跳过 |
| S4 工作台全量拉取 | 🟡 待排期 | 保持既有语义，未改 |
| S5 测试清理偶发 | ✅ 已处理（用户答「要」） | `TestDb.Cleanup` 5×40ms 退避 + 28 文件 159 处替换；连跑 3 次 366/366、零 IOException |
| 可选 1/2/3/5 | 🟡 记录 | 不影响功能，见 §四 |

---

## 附录：历史轮次闭环（v1.1 / v1.2，保留备查）

| 复审问题 | 处理状态 | 落地位置 |
|---|---|---|
| B1 默认 SDK 漂移、无锁定 | ✅ | 仓库根 `global.json` 固定 `8.0.424`（`rollForward=latestPatch`） |
| B2 《12》汇总表旧口径 | ✅ | 《12》v1.72 起逐版校准，现为 v1.83 |
| S1 CS1591 抑制过度 | ✅ | 5 个 csproj 移除 CS1591 抑制项 |
| S2 README 过期 | ✅ | README 已迭代至 v1.61（24 表、自增 Id 主键、文档列表、程序集版本说明） |
| S3 历史文档标注/断链 | ✅ | 《05》v1.2 去 `.tmp` 断链；《06》v1.2 加历史快照横幅 |
| S4 布尔字段白名单 | ✅ | 《14》v1.20 §3.3 登记 `Enable`/`Enabled`/`IncludeUpper`/`ForbidConcession`/`Success` 等例外 |
| S5 Cube 页内嵌 HTML | ✅ | 已迁 `View()`；后因切 WebAPI 版 + Vue 皮肤，结论改为「同类运维页优先并入业务 SPA」 |
| 契约重复定义（v1.2） | ✅ | 收敛到 `NewLife.IQC.Contracts`，`ContractSingleSourceTests` 两项守卫 |
| 表间 `<Relation>` | 🟡 架构债 | 已有 `InspectPlan.Relation.cs` / `ItemMaster.Relation.cs`，剩余关系随建模轮次评估 |

*文档 22 v1.4 结束。本报告为 2026-12-01 时点合规复审，不替代 Doc/05 与 Doc/06 的历史基线。*
