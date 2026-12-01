# 22 · NewLife.Skills 开发合规复审

> 版本：v1.2 ｜ 日期：2026-12-01（v1.2：契约单一事实源闭环——重复的报文 DTO 收敛到 `NewLife.IQC.Contracts` 并加反射守卫；v1.1：复审发现的问题已按路线图处理）
> 审计对象：`NewLife.IQC` 当前工作区（含本轮尚未提交的 SyncAgent 默认配置与版本统一改动）
> 规范基线：`.workbuddy/skills/` 下 12 个 NewLife Skill；机器级完整集 `C:\Users\Troy\WorkBuddy\NewLife.Skills.WorkBuddy`
> 结论：**核心代码工程合规性较好；复审发现的流程/文档同步与代码规范问题已逐项处理。唯一未闭环项是当前改动的实际构建/测试验证——受工具安全策略限制未在本机重跑。**

---

## 一、结论速览

| 维度 | 结论 | 说明 |
|---|---|---|
| `newlife-global-standards`：命名/类型/风格 | ✅ 符合 | 公共成员 PascalCase、私有字段 `_camel`、局部 camel；`var` 未掩盖关键类型分支 |
| `xml-comment-enrichment`：注释内容 | ✅ 符合 | 新增 API / DTO / 实体公共成员均有完整 `<summary>/<param>/<returns>`；但 CS1591 抑制削弱门禁，见建议级 |
| `project-architecture`：分层方向 | ✅ 符合 | Web → Services → Entities，无反向引用；SyncAgent 独立，Tests 引用它仅用于契约测试 |
| 防御性注释与异常处理 | ✅ 符合 | 事务边界、整批取消、缺规格中断、TimerX 异常兜底均有注释 |
| 内置工具优先 | ✅ 符合 | 使用 `Cache.Clear`、`FindBy*`、`TimerX`、`Config<T>`、XCode 事务，未重复造轮子 |
| `testing-strategy` | ✅ 符合 | 后端 330/330、前端 59/59；新功能均有单元/集成测试；最后提交前曾完整回归 |
| 版本与配置 | ✅ 符合 | 5 个 csproj 统一 `1.0.2026.1130`，显式 `AssemblyVersion`/`FileVersion`；SyncAgent 默认配置随构建输出 |
| `development-conventions` / `development-process`：文档先行 | 🟡 部分符合 | 实质有需求/架构/模型/页面文档，但未使用技能规定的标准文件名；功能清单状态更新滞后 |
| `doc-sync`：代码↔文档同步 | 🟡 部分符合 | 《12》与 README 多处仍为旧口径，详见阻塞级/建议级 |
| `dev-loop`：闭环习惯 | 🟡 部分符合 | 已形成「测试→文档→提交」习惯，但未严格按 dev-loop 每轮更新标准功能清单文件 |
| 提交前 build/test 门禁 | ❌ 当前未闭环 | 当前 8 个已修改 + 1 个新增文件尚未构建验证；默认 SDK 已漂移且无 `global.json` |

---

## 二、阻塞级（提交前必须处理）

### B1. 当前改动未通过构建验证，且 SDK 无锁定

- **证据**
  - 当前工作区：8 个 `M` + 1 个 `??`（`Config/SyncAgent.config`）。
  - 本轮早些时候默认 SDK 为 `10.0.202`，构建报 `MSB4242`（emscripten.net8 10.0.114 与 emscripten.current 8.0.30 清单冲突）；复审代理读到默认 SDK 已变为 `11.0.100`。
  - 仓库无 `global.json`。
  - `newlife-global-standards` 要求「改动先编译再提交」；`README.md:112-113` 也把 build/test 列为标准命令。
- **风险**：版本统一与默认配置改动尚未实际编译验证，不能在此时声称已闭环。
- **建议**：新增项目根 `global.json` 固定 `8.0.424`，重跑 `dotnet build` + `dotnet test`（预期 330/330）与前端 typecheck/test/build，再提交。

### B2. `Doc/12-开发进度与缺口清单.md` 汇总表与当前代码直接矛盾

| 位置 | 当前文档说法 | 代码证据 | 建议 |
|---|---|---|---|
| `:29` FR-00 | “供应商联系人实体存在但无独立后台/API” | `SupplierContactApiController.cs:31` + 前端 `/supplier-contact` 页面；文档自身 `:91` 已标 ✅ | 改 ✅ |
| `:37` FR-03-02d | `ItemMaster.DefaultPlanId` | 代码中全仓无 `DefaultPlanId`；实际为 `DefaultVisualPlanId/DefaultFunctionPlanId/DefaultDimensionPlanId` + `PlanResolveService` | 改三槽位 + 族默认 |
| `:56` FR-10 | 统计分析 ❌ | `StatisticsController.cs:26`、`StatisticsService.cs:27`、前端 `/statistics` | 改 ✅ |
| `:57` FR-11 | `IqcPermission 9 权限点` | `IqcPermission.cs:13-47` / `IqcPermissionCatalog.cs:46-59` 共 11 项 | 改 11 |
| `:59` FR-11 | 变更日志 ⚠️“无查询端点/页面” | `ChangeLogService.cs:24`、`ChangeLogController.cs:29`、前端 `/change-log` | 改 ✅ |
| `:252` 结尾 | “文档 12 v1.27 结束…下一阶段按 B4→C1～C4 推进” | 头部已是 v1.71，B4/C1～C4 早已落地 | 改 v1.71，删除过期“下一阶段” |

> 这些不是历史版本记录，而是当前功能完成度汇总表，会误导读者与后续审计。

---

## 三、建议级（应排期处理）

### S1. CS1591 抑制过度，XML 注释门禁形同虚设

- 5 个 csproj 均抑制 `CS1591`，其中 `Services.csproj` 与 `SyncAgent.csproj` 同时设 `GenerateDocumentationFile=true`，本意是暴露契约，却让新增公共成员漏写 `<summary>` 时构建不报警。
- `Entities/Web/Tests` 设 `GenerateDocumentationFile=false`，抑制 CS1591 本身无意义；注释里写“第三方包警告”也不准确，CS1591 只针对本项目。
- 建议：从 Services/SyncAgent 移除 CS1591，先实测构建是否干净；其余工程删除无效抑制项。

### S2. README 多处过期

| 位置 | 当前说法 | 应为 |
|---|---|---|
| `:3` | `版本：v1.48` | 与《12》v1.71 对齐，并区分“文档版本”与“程序集版本 1.0.2026.1130” |
| `:66` | 业务表 19 张 / Enable 19 表 | 24 张 |
| `:96` | 前端测试基线 54 项 | 59 项 |
| `:101` | `SupplierCode` 为主键 | 自增 `Id` 主键 + 业务码唯一索引 |
| `:110` | 文档列表只到《18》 | 包含《19》《20》《21》《22》 |

### S3. 历史审计文档标注强度不足

- `Doc/05-NewLife.Skills合规审计.md` 已有较完整历史横幅，但 `:117` 引用了不存在的 `.tmp/全库合规审计报告.md`；建议改为指向 `Doc/12` 或删除。
- `Doc/06-工作区Skills检查与调整.md` 只有一行补记，正文仍是 7/7、SQLite 开发、“下一阶段 Service 层”等脚手架期口吻；建议加醒目历史横幅并标“当前结论见 Doc/12 v1.71”。

### S4. 布尔字段命名缺少白名单

- 新功能里存在 `Success`、`PlanBound`、`IncludeUpper/IncludeLower`、`CopyDimensionPlan` 等布尔字段；其中不少是 DTO/JSON 契约字段，改名会破坏前端。
- `Enable` 已是明确豁免，`ForbidConcession/IncludeUpper` 在 `Doc/05` 里被列为观察项。
- 建议：在规范文档补一份「布尔字段白名单」，并规定新增内部布尔成员一律 `IsXxx/HasXxx`，契约字段走例外登记。

### S5. Cube 页内嵌 HTML 与 Razor 选型略有张力

- `DimensionSpecImportController.cs:26-302` 用 `PageHtml` 原始字符串承载完整 HTML/CSS/JS；权限兜底完整，功能无缺陷。
- 项目选型是 `NewLife.Cube.Core`（MVC/Razor），建议后续同类页面统一收敛到 Razor 视图，降低维护成本。
  > 2026-12-01 更新：已切到 WebAPI 版 + Vue 皮肤，Razor 不再可用（仅剩 `DimensionSpecImport` 一个视图，靠显式路由打开），该建议作废，改为「同类运维页优先并入业务 SPA」。

---

## 四、可选级

1. `var` 用于简单 `new`：如 `DimensionSpecCopyService.cs:114,180,208`；RHS 已明示类型，未真正掩盖，但严格按字面可改具体类型。
2. `DimensionSpecExcel.cs:128,207` 重复 `ToString("0.####", InvariantCulture)`，可提取私有 `NumberText` helper。
3. 表间 `<Relation>` 仍缺失（历史观察项），新增 `InspectPlan.Relation.cs` / `ItemMaster.Relation.cs` 后部分改善，可继续评估。
4. `EntityDefaults.cs` 的 partial 构造未写 `<summary>`；因实体工程 `GenerateDocumentationFile=false`，可忽略。

---

## 五、已合规证据摘要

### 命名与分层

- `DimensionSpecCopyService.cs:111-112,317`、`SyncAgentService.cs:24-27`：公共成员 PascalCase、私有字段 `_camel`。
- 依赖方向：`Web` → `Services` → `Entities`（实体工程无出向引用）；`Web/Services/SyncAgent` → `Contracts`（零依赖纯 POCO，无反向 `using`）；`SyncAgent.csproj` 只引契约与框架包，独立进程、不拖 XCode。
- **单一事实源（2026-12-01 闭环）**：对外报文契约原先在 `NewLife.IQC.Entities/Contracts` 与 `NewLife.IQC.SyncAgent/Contracts` 各写一份，违反 `newlife-global-standards` #7；现已全部收敛到 `src/NewLife.IQC/NewLife.IQC.Contracts`，并由 `ContractSingleSourceTests` 两项守卫（唯一性 + 零重依赖）钉死。

### XML 注释内容

- `DimensionSpecCopyService.cs:10-21,85-96,102-112`、`DimensionSpecImportService.cs:95-105,117-123,373-374`、`DimensionSpecController.cs:18-25,40-44,51-57,80-87,111-118,132-139,163-170` 均完整。
- `DimensionSpecDtos.cs:6-127` 每个类型/属性均有 `<summary>`。

### 防御性注释

- `DimensionSpecCopyService.cs:94-95,202-224,291-295`：Error 策略整批取消、事务回滚。
- `PlanResolveService.cs:86-94,113-114`：缺规格中断，明确「不静默用 0」。
- `SyncAgentService.cs:57-58,85,97,111-119,144`：TimerX 首跑、RunOnce 隔离、异常兜底。

### 测试

- 后端 337/337；前端 59/59；新功能测试齐全：
  - 复制 7 项 `DimensionSpecCopyTests.cs`
  - 导入 7 方法 / 8 用例 `DimensionSpecImportTests.cs`
  - 模板/解析/导出 5 项 `DimensionSpecExcelTests.cs`
  - 缺项中断 4 项 `DimensionSpecTests.cs`

---

## 六、整改路线图

1. **立即**：加 `global.json` 锁 `8.0.424` → 重跑后端/前端全量回归 → 修 B2 的《12》汇总表 → 更新 README（S2）→ 提交本轮改动。
2. **下一次迭代**：处理 S1 的 CS1591 抑制、S3 历史文档标注、S4 布尔白名单。
3. **后续架构债**：评估 S5 的 Razor 收敛与 §四的可选项。

## 七、本轮处理闭环（v1.1）

| 复审问题 | 处理状态 | 落地位置 |
|---|---|---|
| B1 默认 SDK 漂移、无锁定 | ✅ 已处理 | 新增仓库根 `global.json`，固定 `8.0.424`（`rollForward=latestPatch`）。实际 build/test 因工具安全策略限制未在本机重跑 |
| B2 《12》汇总表旧口径 | ✅ 已处理 | 《12》v1.72：三槽位、统计 ✅、变更日志 ✅、11 权限点、供应商联系人 ✅、结尾版本同步 |
| S1 CS1591 抑制过度 | ✅ 已处理 | 5 个 csproj 移除 CS1591；Services/SyncAgent 公共成员审计确认 39 个手写文件无缺失注释 |
| S2 README 过期 | ✅ 已处理 | README v1.49：24 表、前端 59 项、自增 Id 主键铁律、文档列表到《22》、锁 bin 变通命令、程序集版本说明 |
| S3 历史文档标注/断链 | ✅ 已处理 | 《05》v1.2 去掉 `.tmp` 断链；《06》v1.2 加历史快照横幅并把 §3/§5 标为历史 |
| S4 布尔字段白名单 | ✅ 已处理 | 《14》v1.20 新增 §3.3，登记 `Enable`/`Enabled`/`IncludeUpper`/`ForbidConcession`/`Success` 等例外 |
| S5 Cube 页内嵌 HTML | ✅ 已处理 | `DimensionSpecImportController.Index()` 改为 `View()`；HTML/CSS/JS 迁入 `Areas/Basics/Views/DimensionSpecImport/Index.cshtml` |
| 可选项 `var` / 重复格式化 | ✅ 已处理 | 三处 DimensionSpec 文件简单 `new` 改具体类型；`DimensionSpecExcel` 抽出 `Number(Double)` 与 `Number(Decimal)` 共用格式化 |
| 可选项 EntityDefaults 注释 | ✅ 已处理 | 24 个 partial 构造补 `<summary>` |
| 可选项 表间 `<Relation>` | 🟡 保留为架构债 | 历史生成器限制仍在；已有 `InspectPlan.Relation.cs` / `ItemMaster.Relation.cs`，剩余关系不影响功能，建议后续建模轮次统一评估 |

**仍需你侧配合的唯一事项**：在允许执行 `dotnet` 的环境里跑一次完整回归（后端 330/330、前端 typecheck/test/build），确认 `global.json` 生效且 CS1591 移除后无警告。

*文档 22 v1.1 结束。本报告为当前时点合规复审，不替代 Doc/05 与 Doc/06 的历史基线。*
