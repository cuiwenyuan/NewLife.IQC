# 23 · MVC → WebAPI 切换后 Cube 后台菜单/页面功能缺口审计

| 项 | 值 |
|---|---|
| 版本 | v1.3（2026-12-02） |
| 触发 | 从 `NewLife.Cube.Core`（MVC/Razor）切到 `NewLife.Cube`（WebAPI）+ `NewLife.Cube.Vue` 皮肤后，核实 Cube 后台有哪些菜单/页面功能丢失 |
| 结论先行 | **后端 API 几乎全在（40/40 菜单 URL 返回 200），缺的是皮肤 SPA 的前端视图组件**：17 个菜单有专属视图，21 个只剩通用占位（`ViewResolver ... using fallback`）。业务权限授权入口 `Admin/Role` 有专属视图，不受影响 |
| v1.1 补充（2026-12-02） | 用户指出「以前 MVC 的后端功能，如批量分配/调整物料检验方案，是必要的」。核查结论：后端功能健在，但**页面实际打不开**——详见 §4、§6 |
| v1.2 更正（2026-12-02） | 用户截图实证：`/Basics/InspectPlanBinding` 在 Cube.Vue 后台里显示「该页面是接口型控制器，没有列表页与表单页」——**v1.1 的"页面健在"结论错误，自建页在 WebAPI+皮肤下实际不可用**。根因：皮肤 SPA 菜单走前端路由，把 `/Basics/*` 当接口型控制器渲染提示，未请求后端 `Content()` 页（详见 §6） |
| v1.3 决议（2026-12-02） | 用户拍板：**功能留在 Cube 后台**。①回退删除 v1.2 移植到自研前端的三页；②执行方案 A——隐藏 Cube 后台三条旧菜单（ID 60/61/85 已 Visible=0）；③入口改为收藏/文档直达 URL；④官方 Issue 草稿已整理至《24-Cube官方Issue草稿.md》。详见 §6.3 |
| v1.4 终局（2026-12-02 晚） | **官方 `Cube.Vue 1.1.2026.1202` 支持外链/新窗口菜单**（菜单点击决策：NewWindow=1 → 新标签页；绝对 URL → 整页跳转；相对路径 → 前端路由）。三条菜单恢复显示并指向绝对 URL（`Doc/sql/30-enable-ops-menus.sql`，开发库 `http://localhost:5131`，生产用 :setvar 配实际地址），**菜单点击直达自建页，方案 A 隐藏策略作废**。Doc/24 Issue 1 的核心诉求已被官方解决，提交前建议降级为文档/体验建议 |

---

## 1. 审计方法（可复现）

1. **控制器层**：反编译两版 DLL 列控制器类型做差集。
   - MVC（6.16.2026.1030）44 个，WebAPI（6.16.2026.1128-beta0715）47 个。
   - MVC 独有 4 个：`AppModule`/`CubeHome`/`OAuth`/`ViewTrace`；WebAPI 新增 7 个：`Auth`/`Base`/`EntityTreeApi`/`Lov`/`Mfa`/`NotificationSend`/`Notify`。
   - **修正**：这 4 个"独有"是命名空间/归类差异的误报——数据库菜单 URL（`/Cube/AppModule`、`/Cube/ViewTrace`）实测均 200，后端并未丢失。
2. **菜单层**：`sqlcmd` 查 `Menu` 表全部 URL，逐个 curl 状态码 → 40/40 全 200（SPA 兜底，不能据此判断页面真实可用）。
3. **视图层（关键）**：浏览器控制台 `[ViewResolver] Matched/No match ... using fallback` 才是真相。从运行时 JS（`http://localhost:5131/assets/index-BXMgnHra.js`，2.36 MB）提取 Vite `import.meta.glob` 的视图注册表（`/apps/<app>/src/views/<app>/<controller>/index.vue`），与菜单表按「PascalCase ↔ kebab-case」归一化后精确对照。
4. **交叉验证**：截图中 matched 的 `Admin/XCode`、`Admin/Star`、`Cube/Widget` 均在注册表内；no match 的 `Admin/UserStat`、`Admin/NotificationRecord`、`Cube/Area` 等均不在——完全吻合。

---

## 2. 视图覆盖结果

皮肤 SPA 实际实现的专属视图（17 个，`cube/debug`、`cube/test` 为开发页）：

`admin/access-rule`、`admin/core`、`admin/cube`、`admin/db`、`admin/file`、`admin/index`、`admin/lov`、`admin/mail-config`、`admin/oauthconfig`、`admin/parameter`、`admin/role`、`admin/sms-config`、`admin/star`、`admin/sys`、`admin/user`、`admin/xcode`、`cube/widget`

对照菜单表：

### 2.1 有专属视图（16 个，正常）

`Admin/Core`、`Admin/Cube`、`Admin/Db`、`Admin/File`、`Admin/Index`（含 `Dashboard`/`Main` 子页）、`Admin/Lov`、`Admin/MailConfig`、`Admin/OAuthConfig`、`Admin/Parameter`、`Admin/Role`、`Admin/SmsConfig`、`Admin/Star`、`Admin/Sys`、`Admin/User`、`Admin/XCode`、`Cube/Widget`

### 2.2 只剩通用占位 fallback（21 个，本次缺口）

| 菜单 | 后端控制器 | 业务是否需要 | 备注 |
|---|---|---|---|
| `Admin/Department` | 在 | 否 | Cube 企业/部门管理，本项目未用 |
| `Admin/Log` | 在 | **是（审计）** | 操作日志，业务审计依赖此项 |
| `Admin/Menu` | 在 | 条件需要 | 权限授权时看 `IQC_*` 隐藏菜单；主授权在 `Admin/Role` 完成 |
| `Admin/NotificationRecord` | 在 | 否 | 站内信记录 |
| `Admin/NotificationSend` | 在 | 否 | 站内信发送 |
| `Admin/OAuthLog` | 在 | 否 | OAuth 日志 |
| `Admin/Tenant` | 在 | 否 | 多租户，本项目单租户 |
| `Admin/TenantUser` | 在 | 否 | 多租户 |
| `Admin/UserConnect` | 在 | 否 | 第三方账号绑定 |
| `Admin/UserOnline` | 在 | 否 | 在线用户 |
| `Admin/UserStat` | 在 | 否 | 用户统计 |
| `Admin/UserToken` | 在 | 否 | 令牌管理 |
| `Cube/App` | 在 | 否 | 应用管理 |
| `Cube/AppLog` | 在 | 否 | 应用日志 |
| `Cube/AppModule` | 需复核 | 否 | 应用模块 |
| `Cube/Area` | 在 | 否 | 区域管理 |
| `Cube/Attachment` | 在 | 否 | 附件管理 |
| `Cube/CronJob` | 在 | 否 | 定时任务（本项目用 SyncAgent 独立进程，不走它） |
| `Cube/OrderManager` | 需复核 | 否 | 排序管理 |
| `Cube/PrincipalAgent` | 在 | 否 | 委托代理 |
| `Cube/ViewTrace` | 需复核 | 否 | 视图追踪 |

---

## 3. 判断与建议（待用户拍板）

**关键结论：真正需要补的只有极少数，其余是皮肤通病、不影响 IQC 业务。**

1. **权限授权主路径完好**：`Admin/Role` 有专属视图，上线必做的「Cube 角色勾选 `IQC_*` 菜单权限位」（《18》）可正常完成。`Admin/Menu` 虽是 fallback，但仅是查看菜单列表，不影响授权写入。
2. **`Admin/Log`（操作日志）是唯一业务相关缺口**：需求《01》有"操作日志"确认项。不过业务侧另有 `ChangeLogController`（FR-11，关键字段变更留痕）和 `/ChangeLog` 前端页在，框架级 `Admin/Log` 缺失是否构成缺口，取决于客户是否要看"登录/系统级"操作日志——**待确认**。
3. **其余 19 个**是 Cube 企业级功能（多租户、在线用户、令牌、OAuth、定时任务、视图追踪等），本项目不用，**无需补**；它们在任何 NewLife.Cube.Vue 部署里都是占位页，不是本项目切换导致的回归。
4. **补齐方式**（若确认要补 `Admin/Log`）：`Cube.Vue` 是编译进 DLL 的闭源皮肤，无法增量加视图组件。可选：
   - 给 `Admin/Log` 加一个自建 Razor 运维页（仿 `Basics/DataPull` 三页的做法，显式 `MapControllerRoute` + `TokenCookieBridgeMiddleware` 还原 Bearer），届时菜单 URL 改指向自建页；
   - 或干脆用业务侧 `/ChangeLog` 页覆盖该需求，不动 Cube。

---

## 4. IQC 自建后端功能核查（v1.1，回应"批量分配检验方案等必要功能是否丢失"）

**结论：这些功能全部健在，切换时已处理，本次无需补。** 上表 §2.2 的 21 个 fallback 全是 **Cube 框架自带**菜单，与 IQC 自建功能无关——此前表述容易让人误以为"业务功能丢了"，此处澄清。

### 4.1 三个自建运维页（非 EntityController，需显式路由）

| 页 | 菜单 | 形态 | 依赖 API | 状态 |
|---|---|---|---|---|
| 主数据拉取 | DataPull (65) | `Content()` 自包含 HTML | `/api/sync/*` | ✅ 在 |
| **方案绑定（含批量换版）** | InspectPlanBinding (66) | `Content()` 自包含 HTML | `/api/plan-binding/*` | ✅ 在 |
| 尺寸规格维护 | DimensionSpecImport (69) | Razor `View()` | `/api/dimension-spec/*` | ✅ 在 |

- 三页在 `Program.cs` 有显式 `MapControllerRoute`（`iqc_page_data_pull` / `iqc_page_plan_binding` / `iqc_page_dimension_spec`）——因为 WebAPI 版 Cube 不再注册区域约定路由，不显式映射就会掉进皮肤 SPA 兜底变空白。**这个坑切换时已修**（Program.cs 有注释说明）。
- 浏览器直接导航带不了 Bearer，靠 `TokenCookieBridgeMiddleware` 把同源 Cookie `iqc_at` 还原成 `Authorization: Bearer`；页面内 fetch 用 `credentials: 'same-origin'`，两者配合。
- 实测未登录访问三页均 401（正确拦截）；`/api/Basics/InspectPlan` 等通用实体 API 401（存在，需登录）。

### 4.2 用户点名的"批量分配/调整物料检验方案"

逐项核对后端实现，功能完整：

- `PlanBindingController` 端点齐全：`GET /api/plan-binding`、`POST publish`、`POST bind`（料号批量绑定）、`POST family-default`（族默认）、`POST rebind`（批量换版）。
- 页面 UI 含：方案库列表、族默认模板、**料号例外绑定（三槽位）**、**批量换版**（原版本→目标版本整体切换，服务端 `PlanBindingService.Rebind` 实现）、发布、保存。
- 另有 `DimensionSpecCopyService`（13.8 KB）支撑"从源料号批量复制尺寸规格 + 连带测量模板"，功能同样健在。

### 4.3 12 个实体维护页（EntityController<T>）

供应商/物料/检验方案/检验项字典/缺陷字典/产品族/规格族/收货单/收货行/供应商联系人/系统参数/方案明细——WebAPI 版下不再有 Razor 页，改由 `/api/[area]/[controller]` + Vue 皮肤通用实体页承载，端点实测存在（401=需登录，非 404）。**这是切换的预期行为，不是功能丢失**。

---

## 5. 待确认清单

- [ ] `Admin/Log` 框架操作日志是否要补？（业务侧已有 `ChangeLog`，倾向不补）
- [ ] `Admin/Menu` 是否需要专属视图？（授权在 `Admin/Role` 已完成，倾向不补）
- [ ] 其余 19 个企业功能是否确认不用？（倾向确认不用，从菜单隐藏以免误导用户）
- [x] IQC 自建运维功能（批量分配检验方案等）是否丢失？→ 后端在，但**页面打不开**（v1.2 更正，见 §6）

---

## 6. 自建页为何打不开：根因与修复方案（v1.2，2026-12-02）

### 6.1 实证与根因

- 用户截图：`http://localhost:5131/Basics/InspectPlanBinding` 显示「该页面是接口型控制器，没有列表页与表单页。请在接口文档或自定义页面中使用」，左侧菜单"方案绑定"高亮——这是 **Cube.Vue 皮肤 SPA 的自动页面引擎提示**（文案 key `autoPage.noEntityPage`，内嵌在皮肤 DLL 的前端 JS 里）。
- curl 带假 Cookie 直请求：`/Basics/InspectPlanBinding` → **401 JSON**（说明后端 MVC 控制器**已被匹配**，只是 token 无效）；`/Basics/NoSuchPage` → **200 SPA index.html**（不存在路径才走 `MapFallbackToFile`）。
- **根因**：菜单点击由皮肤 SPA 前端路由接管，SPA 把 `/Basics/InspectPlanBinding` 当成一个"无实体元数据的接口型控制器"，直接渲染提示页，**根本没有向后端请求 `Content(PageHtml)`**。后端控制器与显式 `MapControllerRoute` 都是好的——用地址栏整页刷新能拿到真页，但从菜单点进去永远看到提示。
- 反编译佐证：`CubeService.UseCube` → `app.UseRouter()` 内注册 `CubeSkinService.MapFallback`（`MapFallbackToFile("index.html")`）；SPA 视图注册表只有 17 个专属视图，没有 `/Basics/*` 自建页对应项。
- 排除项：Menu 表有 `NewWindow` 字段，但皮肤 JS 代码逻辑区未使用该字段跳转（只有 i18n 文案），靠设 `NewWindow=1` 绕开 SPA 路由**不可行**。

### 6.2 三个候选方案（待用户拍板）

| 方案 | 做法 | 优点 | 代价 |
|---|---|---|---|
| **A. 前端 SPA 内重建三页**（推荐） | 在 `NewLife.IQC.Frontend` 加 3 个 Vue 页面（方案绑定/尺寸规格/主数据拉取），走已有 `/api/plan-binding`、`/api/dimension-spec`、`/api/sync`；菜单 URL 改到 SPA hash 路由或业务 SPA 内加入口 | 与现有自研前端一致、体验好、不依赖 Cube 皮肤；原 `Content()` 页可保留给直接 URL 访问 | 三页 UI 需重写（方案绑定页内联 JS 约 400 行，可移植）；工作量中等 |
| **B. 自建页脱离 Cube 菜单，独立入口** | 保留后端 `Content()` 页，在业务 SPA 里加链接 `target=_blank` 直接打开 `http://<host>/Basics/InspectPlanBinding`（整页请求，绕开 SPA 路由） | 改动最小，零 UI 重写 | 用户需从业务 SPA 进，Cube 后台菜单点进去仍是提示页（需隐藏或改这三个菜单的 URL 指向外部） |
| **C. 等 Cube 皮肤更新** | 等官方支持"自定义页面菜单"或注册自定义视图 | 无自研成本 | 时间不可控，当前不可用 |

### 6.3 方案 A 已落地（2026-12-02，v1.3 更正：改为"隐藏菜单 + 直达 URL"）

> **v1.3 决议（用户拍板）**：v1.2 曾把三页移植到自研 Vue 前端（PlanBinding/DimensionSpec/DataPull 三个视图 + 2 个 API 封装 + 路由/导航），但用户澄清本意是**功能留在 Cube 后台**，不是搬进业务前端。最终落地：
>
> 1. **已回退删除**自研前端三页及 `api/planBinding.ts`、`api/dimensionSpec.ts`、`api/sync.ts` 新增部分、三条路由、三个导航项（vitest 59/59 回归通过）；
> 2. **Cube 后台三条旧菜单已隐藏**（方案 A：`UPDATE Menu SET Visible=0 WHERE ID IN (60,61,85)`，2026-12-02 已执行，3 行生效；菜单缓存重启宿主或等 XCode 缓存过期后生效）；
> 3. **入口**（v1.4 已升级为菜单直达）：~~浏览器收藏/文档记录直达 URL~~ → 登录 Cube 后台点菜单即新标签页打开（外链菜单已启用，见决议表 v1.4 行）：
>    - `http://<host>:5131/Basics/DataPull`（主数据拉取）
>    - `http://<host>:5131/Basics/InspectPlanBinding`（方案绑定）
>    - `http://<host>:5131/Basics/DimensionSpecImport`（尺寸规格导入）
> 4. **官方 Issue 已整理**：见《24-Cube官方Issue草稿.md》（① SPA 菜单无法打开接口型控制器页面且无外链机制；② 皮肤 axios 白名单缺 `/Notify/` 致站内信 404），待用户提交 GitHub。

菜单点击行为已实证为**皮肤层死结**（SPA 前端路由不发现 HTTP 请求、皮肤 JS 无外链分支、`NewWindow` 仅 MVC 版外壳使用、视图注册表编译期定死在 DLL），不改皮肤源码无解——故隐藏菜单是过渡期唯一不误导用户的做法。

（以下为 v1.2 历史记录，方案 A 的原始含义已被 v1.3 更正取代）

<details>
<summary>历史：v1.2 曾移植三页到自研前端（已回退）</summary>

| 曾新增 | 路由 | 曾新增 API 封装 | 移植来源 |
|---|---|---|---|
| PlanBindingView.vue | `/#/plan-binding` | `api/planBinding.ts`（6 端点） | `InspectPlanBindingController.Content()` 内联 JS |
| DimensionSpecView.vue | `/#/dimension-spec` | `api/dimensionSpec.ts`（5 端点 + 2 下载） | `DimensionSpecImport/Index.cshtml` |
| DataPullView.vue | `/#/data-pull` | 扩展 `api/sync.ts`（+2 端点） | `DataPullController.Content()` |

验证：`vue-tsc --noEmit` 0 错误；vitest 59/59；`vite build` 成功。回退后同样验证通过。

</details>
