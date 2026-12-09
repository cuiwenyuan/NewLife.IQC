# Cube 自建皮肤与运维页升级

> 版本：v1.9 ｜ 日期：2026-12-09 ｜ 本版：方案绑定页 tab「料号例外」改名「料号模板」（用户拍板：用户视角即料号级模板设置；解析规则术语「料号例外 > 分类默认」在文档/代码注释保留），页头与分类 tab 文案同步；上一版：v1.8 ｜ 料号维护页列表加「物料组」列、编辑弹窗加只读物料组行（ERP/OA 同步下发不可改）；`web/dist` 已重建入库。上一版：v1.7 ｜ 状态：已落地（代码 + `web/dist` 入库；6 个自建覆盖页）；本版：检验方案（Menu 57）加皮肤覆盖页 `views/Basics/InspectPlan/`——引擎列表 + `extraRowActions` 行内发布（`useIqcPage` Capability 探测），方案绑定页加定位说明与「产品分类」直达链接；尺寸规格导入页导入失败错误行逐行展示；`web/dist` 已重建入库
> 参考：`cuiwenyuan/NewLife.EFBM` 的 `Doc/前端皮肤基线升级计划.md`、`src/EFBM.CubeSkin` 及原四个运维页源码。
> 历史版本记录：仅保留本轮决策，后续演进见 Git 历史 `git log --follow Doc/21-Cube自建皮肤与运维页升级.md`。

> v1.4 要点：五个自建页统一继承 `IqcOpsController`；料号维护与分类维护均为点选页，分类 / 外观模板在表单层必选而数据库允许 0（0 = 该类不检）；`ItemCategory.Name` 唯一索引即业务码，改名级联刷新料号冗余名。
> v1.3 要点：补皮肤嵌入资源命名约束（`%(RecursiveDir)` 双替换）与 `SkinResourceTests` 3 项守卫。
> v1.2 要点：恢复「登录态 + 细粒度业务权限点」两层口径（`canWrite` 与端点同判据，原 20 个动作口径表见 §4.6，现为 26 个，契约测试锁定）；`web/dist` 入库并加编译期校验；下载端点先判 `content-type` 再落盘。

## 1. 背景与结论

IQC 的原四个 Cube 后台运维页长期以 `Content(PageHtml)` / Razor 直出，登录态靠 `iqc_at` Cookie 桥还原 Bearer；菜单因官方 Vue 皮肤无法打开非实体控制器页而被隐藏，只能地址栏直达。跨站独立部署时 Cookie 桥受 `SameSite` 限制，页面会 401。本轮产品分类改造后扩展为五个自建页，但统一沿用这套「菜单 + SPA + JSON」链路。

参考 EFBM 已落地的做法，本轮采用**方案 A：完整自建 Cube 皮肤**：

1. 新增独立皮肤工程 `NewLife.IQC.CubeSkin`，实现 `ICubeSkin`，前端产物嵌入 DLL。
2. 官方 Vue 皮肤 DLL 与 IQC 自建皮肤 DLL **共存**；通过 `Iqc:SpaSkin` 切换，同一时刻只提供一套资源。
3. 五个运维页迁入皮肤微应用 `apps/iqc`（含料号维护、产品分类维护），后端控制器只提供 JSON 接口与 `Capability`，不再输出 HTML。
4. 菜单 URL 回归 `/Basics/{Controller}`、`Visible=true`、`NewWindow=false`，从 Cube 后台菜单可直接进入。
5. 业务 API 认证统一走 Bearer；删除 `TokenCookieBridgeMiddleware` 与 `Program.cs` 中 5 条自建页显式路由。

## 2. 范围

| 页面 | 原实现 | 新实现 |
|---|---|---|
| 主数据拉取 | `DataPullController` 内联 HTML，调用 `/api/sync/*` | `apps/iqc/src/views/Basics/DataPull/`，调用 `/api/Basics/DataPull/*` |
| 分类模板绑定 | `InspectPlanBindingController` 内联 HTML，调用 `/api/plan-binding` | `apps/iqc/src/views/Basics/InspectPlanBinding/`，调用 `/api/Basics/InspectPlanBinding/*`；页签为「方案库 / 产品分类默认 / 料号例外 / 批量换版」 |
| 尺寸规格导入 | `DimensionSpecImportController` + Razor，调用 `/api/dimension-spec` | `apps/iqc/src/views/Basics/DimensionSpecImport/`，调用 `/api/Basics/DimensionSpecImport/*`（含 quick/模板/导入/统计与下载；就地补录按 `CategoryId`） |
| 料号维护 | `ItemMasterController` Cube 通用表单 | `apps/iqc/src/views/Basics/ItemMaster/`，调用 `/api/Basics/ItemMaster/*`；产品分类 / 外观模板点选必选 |
| 产品分类 | 无（新增页） | `apps/iqc/src/views/Basics/ItemCategory/`，调用 `/api/Basics/ItemCategory/*`；分类承载三张默认模板，禁止物理删除 |

旧 `SyncController` / `PlanBindingController` / `DimensionSpecController` 的运维页端点不再保留。业务前端仍在用的「缺规格就地补录」等能力改指新控制器端点并同步更新前端调用。

## 3. 架构链路

```text
Cube 菜单 URL /Basics/X
  → 官方 menuRoutes.registerMenuRoutes
  → resolvePageComponent 命中 apps/iqc/src/views/Basics/X/index.vue
  → DefaultListPage.vue（Section 覆盖菜单页）/ index.vue（深链直达）
  → apps/iqc/src/api/admin.ts（复用官方 client / token / resolveRequestUrl）
  → GET /api/Basics/X/Capability + 业务动作
  → IqcOpsController 子类（[EntityAuthorize] + {code,message,data}）
```

菜单与深链两条路指向同一个页面组件，避免官方 SPA 菜单点击与地址栏直达出现空白页。

## 4. 必须遵守的规则

### 4.1 版本与基线

1. 当前基线：上游 `NewLifeX/NewLife.Cube` commit `79f852ba0b453138e214642214352f6e7673f2f9`；`NewLife.Cube.Vue/web/` 486 文件 + `packages/cube/` 55 文件；NuGet `NewLife.Cube 6.17.2026.1202` + `NewLife.Cube.Vue 1.1.2026.1202`。
2. 后端包与前端基座必须同批评审、同批提交；只升 NuGet 不升 `web/` 基座会造成静默分叉。
3. `tools/check-skin-base.sh` 必须为 0 才能发版；退出码 2=官方文件被改，3=清单本身异常。哈希口径必须是 `git hash-object`，不能自己拼 `sha1('blob …')`。
4. 升级用 `tools/update-skin-base.sh --dry-run <commit>` 预演，再执行覆盖；5 个定制文件与 `apps/iqc`、`dist` 永远跳过。
5. 定制白名单：`.gitignore`、`vite.config.ts`、`configs/config.ts`、`configs/microAppConfig.json`、`public/favicon.ico`。

### 4.2 构建与资源

6. `web/dist` 必须入库；`dotnet build` 不依赖 Node 现场构建。仓库根 `.gitignore` 的 `dist/` 规则已对 `src/NewLife.IQC/NewLife.IQC.CubeSkin/web/dist/` 开白名单，csproj 另有 `EnsureSkinDistExists` 前置校验：缺 `index.html` 直接编译失败，避免安静产出一个没有静态资源的皮肤 DLL（现场只表现为 `/assets/*` 全 404）。
7. 嵌入资源 LogicalName 前缀 `NewLife.IQC.CubeSkin.wwwroot.` 必须与 `IqcSkin.CreateFileProvider()` 一致；目录分隔符用点号，Windows `%(RecursiveDir)` 的反斜杠必须替换，否则 `/assets/*` 全 404。
8. `IQC:SpaSkin` 非空时覆盖数据库 `CubeSetting.SpaSkin`；启动日志显示的皮肤名不能作为判据，必须看 `GET /` 返回的 `index-*.js` 哈希。
9. 发布目录必须同时存在 `NewLife.Cube.Vue.dll` 与 `NewLife.IQC.CubeSkin.dll`，这是现场回退开关。

### 4.3 页面与路由

10. 每个自定义页必须有 `DefaultListPage.vue`（菜单 Section 覆盖）和 `index.vue`（深链 customView）两份入口，缺一不可。
11. Section 文件名必须 PascalCase；目录路径必须与菜单 URL 完全一致。
12. 菜单 URL 固定 `/Basics/{Controller}`，`NewWindow=false`，`Visible=true`；幂等校正，不删除重建菜单，保留 Menu ID 与角色权限串。校正按控制器全名匹配，**不依赖菜单 Id**（Id 各库自增不同）。
13. 删除 `Program.cs` 中 5 条运维页显式路由；保留会使 `Index()` 的 Redirect 形成自环。
14. 不手写 `router.addRoute()`；隐藏页用 `externalRoutes` 声明；不得覆盖 `/login`、`/loading`、`/unauthorized` 和 catch-all。

### 4.4 后端契约

15. 一页一控制器，继承 `IqcOpsController`；`Index()` 只 `Redirect` 到 SPA 路由，不再 `Content(PageHtml)` / `View()`。
16. 统一响应 `{code,message,data}`，`code=0` 表示成功；字段名保持小写，避免 Cube 改 JsonOptions 后前端静默取到 `undefined`。
17. 权限由服务端 `Capability` 下发 `canWrite/canDelete/operatorName`，前端只按结果隐藏按钮，不硬编码菜单 ID。`canWrite` 的判据必须与写动作上的授权特性**同源**，否则会出现「按钮能点、接口 403」。
18. 写操作二次确认走 `X-Confirm` 头；确认与权限正交，确认防手滑，权限由授权特性判定。
19. 权限分两层，缺一不可：`[EntityAuthorize]` 只管**登录态**，细粒度动作由 `[IqcPermission(IqcPermission.Xxx)]` 判定（`IQC_*` 隐藏权限菜单 + 角色授权）。五个运维页是**非实体控制器**，菜单位（查看/修改）只表达「能否进这一页」，表达不了「能否配置方案 / 能否创建检验单」，所以**不能用 `PermissionFlags` 代替业务权限点**。
20. 迁移前后权限点必须一一对应：`PullReceipts`→`CreateOrder`、主数据拉取/检验方案绑定/规格导入导出/分类默认模板绑定→`ConfigurePlan`、`Status`/`Quick`/`Categories`/料号基础字段与分类/**料号级模板绑定**/分类 CRUD 与启停→`EnterResult`。当前 26 个动作口径已由 `IqcOpsContractTests.OpsActions_MustKeepLegacyBusinessPermission` 锁定，改特性会红。
    - 2026-12-08 调整：`ItemMasterController.BindPlans` 由 `ConfigurePlan` 改为 `EnterResult`（检验员可在业务 SPA 自行维护料号级模板；分类级默认模板仍 `ConfigurePlan`），契约测试同步。
21. 旧 `/api/sync`、`/api/plan-binding`、`/api/dimension-spec` 运维端点删除；业务前端调用同步改到新端点。

### 4.5 前端请求与安全

22. 请求层复用官方 `client`、`getAccessToken()`、`resolveRequestUrl()`，不自建 axios 实例；兼容子路径部署。
23. 401 由官方 client 清令牌并带 `redirect` 跳登录页；页面只归类错误文案，不自行弹「回首页重新登录」。
24. 下载端点按 blob 读取并从 `content-disposition` 取文件名；令牌在头里，不能 `window.open`。下载端点的业务失败仍是 `200 + JSON`，请求层必须先看 `content-type` 再落盘，否则会把错误 JSON 存成 `.xlsx`。
25. Cookie 桥移除后，自建页与业务 SPA 统一 Bearer；跨站独立部署不再依赖 `iqc_at`。

### 4.6 落地后的端点清单

| 页面 | 读接口 | 写接口 | 业务权限点 | 备注 |
|---|---|---|---|---|
| DataPull | `Capability`、`Status` | `PullReceipts`、`PullSuppliers`、`PullItemMasters` | `Status`=EnterResult；`PullReceipts`=CreateOrder；主数据=ConfigurePlan | `since` 为可选 query；成功刷新水位 |
| InspectPlanBinding | `Capability`、`Board` | `Publish`、`Bind`、`Rebind` | 全部 `ConfigurePlan` | 产品分类默认改在分类页绑定；换版前端二次确认 |
| DimensionSpecImport | `Capability`、`Sources`、`Rows`、`Stats`、`Categories` | `Import`（multipart `file`）、`Copy`、`Quick` | 维护类 `ConfigurePlan`；`Quick`/`Categories`=`EnterResult` | 模板/导出走 `Template`、`Export` 文件流；blob + `content-disposition` 下载 |
| ItemMaster | `Capability`、`Board` | `Save`、`Toggle`（`EnterResult`）、`BindPlans`（`ConfigurePlan`） | 两层权限；分类与外观模板在表单层必选，0 = 该类不检 | 只列已发布且启用的模板；改名级联由分类页触发 |
| ItemCategory | `Capability`、`Board` | `Save`、`SetEnable`、`RefreshNames`（`EnterResult`）、`BindPlans`（`ConfigurePlan`） | 两层权限；写操作按动作带 X-Confirm | 分类不允许物理删除；`Name` 唯一索引即业务码；改名级联刷新料号冗余名 |

### 4.6.1 列表分页（2026-12-09）

料号到 2819 条后，`ItemMaster/Board` 与 `InspectPlanBinding/Board` 整表返回 + 前端整表渲染直接把页面拖成「无响应」。两处读接口改为服务端分页，**动作名不变**（仍 26 个动作口径，权限点不动）：

| 项 | 口径 |
|---|---|
| 查询参数 | `pageIndex`（从 1）/ `pageSize`（默认 50、上限 200）/ `keyword`（料号、名称、分类名模糊）/ `onlyUncategorized`、`onlyMissingVisual`（料号页）/ `categoryId`（方案绑定） |
| 返回 | `items` 只含当页；`totalCount` 为过滤后的全量；`pageIndex` / `pageSize` 回显实际生效值（前端据此纠正） |
| 参数归一 | `IqcOpsController.NormalizePaging`：页码 `<1` 归 1，页大小缺省 50、超 200 截到 200 |
| 计数 | 料号页的「未分类 / 缺外观」角标改由服务端全量计数（`CountUncategorized` / `CountMissingVisual`）；分页后前端自己数当页会骗人 |
| 字典 | 分类与模板选项仍全量——下拉与槽位解析要用，量级几百以内 |
| 未保存改动 | 方案绑定页换页**不清** `pending`，只有「刷新」与写操作成功后才清，避免翻页静默丢改动 |

`Capability` 自身只要求登录 + 本页 `Detail`；`canWrite` = 命中本页声明的业务权限点，或拥有当前菜单「修改」位（兜底换库场景）。

业务 SPA 仍在用的端点已同步改址：`POST /api/Basics/DimensionSpecImport/Quick`、`GET /api/Basics/DimensionSpecImport/Categories`；请求/返回字段 `specFamilyId` / `specFamilyBound` 分别改为 `categoryId` / `categoryBound`。

## 5. 验收

- [x] 基线校验脚本退出码 0（535 文件、跳过 5 个定制文件）；`NewLife.Cube.Vue.dll` 与 `NewLife.IQC.CubeSkin.dll` 均参与编译。
- [x] `GET /` 实测：IQC 当前入库 `dist/index.html` 指向 `index-hkhWY-_2.js`，Vue 回退历史实测 `index-CFG7Bx-u.js`；两套 hash 不同，新 `dist` 含 `iqc-*.js` 与五个自建页 chunk（`ItemCategory`、`ItemMaster` 已入产物）。
- [x] 五个页面均有 `DefaultListPage.vue` + `index.vue`，菜单 URL 与深链共用组件；启动日志确认菜单被校正、幽灵基类菜单被清理；数据库核对 60/65/66/69/92 五条 URL 正确。
- [ ] 管理员/只读账号按钮显隐、401 回跳带 redirect、模板下载/Excel 导入/二次确认浏览器实测（待现场账号验收）。
- [x] 后端 0 警告 0 错误、测试全绿（含新增「每个动作同时挂登录态与细粒度业务权限」守卫；数量口径见《07》文首）；业务前端类型检查通过、67/67、构建成功；皮肤微应用 `vite build` 成功（`iqc-*.js` + 五页 chunk）。
- [x] 路由实测：`/api/Basics/{五页}/{Action}` 均可达（未登录 401 JSON），SPA 壳由皮肤对 `/Basics/{Controller}` 直出，`Index()` 的 Redirect 仅作官方皮肤回退时的入口。
- [x] `Iqc:SpaSkin=Vue` 实测可回退官方皮肤，数据库无需改动；五个自建页在官方皮肤下资源 404。

> 说明：`apps/iqc` 自身类型检查 0 错误；vendored 官方基线仍有 22 处既有 `vue-tsc` 报错（`DefaultRow` 与页面具体类型不匹配等），按基线治理规则不得修改官方文件，故不纳入本次修复。`vite build` 不依赖类型检查结果，已成功产出 `web/dist`。

## 6. 回滚

现场紧急回退只改配置 `Iqc:SpaSkin=Vue` 并重启进程，不换发布包、不动数据库。官方皮肤能打开基础后台，但不含 IQC 五个运维页；代码回退则 revert 本批提交并重建 `dist`。注意：产品分类改造已执行 `Doc/sql/36`，数据库结构已变化（族表已 DROP、旧列已删），回退代码必须同时准备 36 号脚本的备份还原，不能只改配置。
