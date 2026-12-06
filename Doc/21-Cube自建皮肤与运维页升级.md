# Cube 自建皮肤与运维页升级

> 版本：v1.1 ｜ 日期：2026-12-06 ｜ 状态：已落地（代码 + `web/dist` 入库；未提交 Git）
> 参考：`cuiwenyuan/NewLife.EFBM` 的 `Doc/前端皮肤基线升级计划.md`、`src/EFBM.CubeSkin` 及四个运维页源码。
> 历史版本记录：仅保留本轮决策，后续演进见 Git 历史 `git log --follow Doc/21-Cube自建皮肤与运维页升级.md`。

## 1. 背景与结论

IQC 的四个 Cube 后台运维页长期以 `Content(PageHtml)` / Razor 直出，登录态靠 `iqc_at` Cookie 桥还原 Bearer；菜单因官方 Vue 皮肤无法打开非实体控制器页而被隐藏，只能地址栏直达。跨站独立部署时 Cookie 桥受 `SameSite` 限制，页面会 401。

参考 EFBM 已落地的做法，本轮采用**方案 A：完整自建 Cube 皮肤**：

1. 新增独立皮肤工程 `NewLife.IQC.CubeSkin`，实现 `ICubeSkin`，前端产物嵌入 DLL。
2. 官方 Vue 皮肤 DLL 与 IQC 自建皮肤 DLL **共存**；通过 `Iqc:SpaSkin` 切换，同一时刻只提供一套资源。
3. 四个运维页迁入皮肤微应用 `apps/iqc`，后端控制器只提供 JSON 接口与 `Capability`，不再输出 HTML。
4. 菜单 URL 回归 `/Basics/{Controller}`、`Visible=true`、`NewWindow=false`，从 Cube 后台菜单可直接进入。
5. 业务 API 认证统一走 Bearer；删除 `TokenCookieBridgeMiddleware` 与 `Program.cs` 中 5 条自建页显式路由。

## 2. 范围

| 页面 | 原实现 | 新实现 |
|---|---|---|
| 主数据拉取 | `DataPullController` 内联 HTML，调用 `/api/sync/*` | `apps/iqc/src/views/Basics/DataPull/`，调用 `/api/Basics/DataPull/*` |
| 分类模板绑定 | `InspectPlanBindingController` 内联 HTML，调用 `/api/plan-binding` | `apps/iqc/src/views/Basics/InspectPlanBinding/`，调用 `/api/Basics/InspectPlanBinding/*` |
| 尺寸规格导入 | `DimensionSpecImportController` + Razor，调用 `/api/dimension-spec` | `apps/iqc/src/views/Basics/DimensionSpecImport/`，调用 `/api/Basics/DimensionSpecImport/*`（含 quick/模板/导入/统计与下载） |
| 重算归族 | `ItemMasterController.FamilyRecalc[Post]` 内联小页 | 独立 `FamilyRecalcController`，路由 `/Basics/FamilyRecalc` 与 `/api/Basics/FamilyRecalc/*` |

旧 `SyncController` / `PlanBindingController` / `DimensionSpecController` 的运维页端点不再保留；业务前端仍在用的「缺规格就地补录」等能力改为指向新控制器端点并同步更新前端调用。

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

6. `web/dist` 必须入库；`dotnet build` 不依赖 Node 现场构建。
7. 嵌入资源 LogicalName 前缀 `NewLife.IQC.CubeSkin.wwwroot.` 必须与 `IqcSkin.CreateFileProvider()` 一致；目录分隔符用点号，Windows `%(RecursiveDir)` 的反斜杠必须替换，否则 `/assets/*` 全 404。
8. `IQC:SpaSkin` 非空时覆盖数据库 `CubeSetting.SpaSkin`；启动日志显示的皮肤名不能作为判据，必须看 `GET /` 返回的 `index-*.js` 哈希。
9. 发布目录必须同时存在 `NewLife.Cube.Vue.dll` 与 `NewLife.IQC.CubeSkin.dll`，这是现场回退开关。

### 4.3 页面与路由

10. 每个自定义页必须有 `DefaultListPage.vue`（菜单 Section 覆盖）和 `index.vue`（深链 customView）两份入口，缺一不可。
11. Section 文件名必须 PascalCase；目录路径必须与菜单 URL 完全一致。
12. 菜单 URL 固定 `/Basics/{Controller}`，`NewWindow=false`，`Visible=true`；幂等校正，不删除重建菜单，保留 Menu ID 与角色权限串。
13. 删除 `Program.cs` 中 5 条运维页显式路由；保留会使 `Index()` 的 Redirect 形成自环。
14. 不手写 `router.addRoute()`；隐藏页用 `externalRoutes` 声明；不得覆盖 `/login`、`/loading`、`/unauthorized` 和 catch-all。

### 4.4 后端契约

15. 一页一控制器，继承 `IqcOpsController`；`Index()` 只 `Redirect` 到 SPA 路由，不再 `Content(PageHtml)` / `View()`。
16. 统一响应 `{code,message,data}`，`code=0` 表示成功；字段名保持小写，避免 Cube 改 JsonOptions 后前端静默取到 `undefined`。
17. 权限由服务端 `Capability` 下发 `canWrite/canDelete/operatorName`，前端只按结果隐藏按钮，不硬编码菜单 ID。
18. 写操作二次确认走 `X-Confirm` 头；确认与权限正交，确认防手滑，权限由 `[EntityAuthorize]` 判定。
19. 旧 `/api/sync`、`/api/plan-binding`、`/api/dimension-spec` 运维端点删除；业务前端调用同步改到新端点。

### 4.5 前端请求与安全

20. 请求层复用官方 `client`、`getAccessToken()`、`resolveRequestUrl()`，不自建 axios 实例；兼容子路径部署。
21. 401 由官方 client 清令牌并带 `redirect` 跳登录页；页面只归类错误文案，不自行弹「回首页重新登录」。
22. 下载端点按 blob 读取并从 `content-disposition` 取文件名；令牌在头里，不能 `window.open`。
23. Cookie 桥移除后，自建页与业务 SPA 统一 Bearer；跨站独立部署不再依赖 `iqc_at`。

### 4.6 落地后的端点清单

| 页面 | 读接口 | 写接口 | 备注 |
|---|---|---|---|
| DataPull | `Capability`、`Status` | `PullReceipts`、`PullSuppliers`、`PullItemMasters` | `since` 为可选 query；成功刷新水位 |
| InspectPlanBinding | `Capability`、`Board` | `Publish`、`Bind`、`BindFamilyDefault`、`Rebind` | 除 Publish 外走 JSON DTO；换版前端二次确认 |
| DimensionSpecImport | `Capability`、`Sources`、`Rows`、`Stats`、`SpecFamilies`、`FamilyReference` | `Import`（multipart `file`）、`Copy`、`Quick` | 模板/导出走 `Template`、`Export` 文件流；blob + `content-disposition` 下载 |
| FamilyRecalc | `Capability` | `Recalc` | 必须带 `X-Confirm: Recalc`；只填空缺产品族 |

业务 SPA 仍在用的三个端点已同步改址：`POST /api/Basics/DimensionSpecImport/Quick`、`GET /api/Basics/DimensionSpecImport/SpecFamilies`、`GET /api/Basics/DimensionSpecImport/FamilyReference`。

## 5. 验收

- [x] 基线校验脚本退出码 0（535 文件、跳过 5 个定制文件）；`NewLife.Cube.Vue.dll` 与 `NewLife.IQC.CubeSkin.dll` 均参与编译。
- [x] `GET /` 实测：`IQC` → `index-DVLZA6Im.js`、`Vue` → `index-CFG7Bx-u.js`；`iqc-*.js` 与四页 chunk 在 IQC 下 200、Vue 下 404。
- [x] 四个页面均有 `DefaultListPage.vue` + `index.vue`，菜单 URL 与深链共用组件；启动日志确认 3 项菜单被校正、幽灵基类菜单被清理；数据库核对 60/61/85/91 四条 URL 正确。
- [ ] 管理员/只读账号按钮显隐、401 回跳带 redirect、模板下载/Excel 导入/二次确认浏览器实测（待现场账号验收）。
- [x] 后端 0 警告 0 错误、测试 387/387；业务前端类型检查通过、67/67、构建成功；皮肤微应用 `vite build` 成功（`iqc-*.js` + 四页 chunk）。
- [x] `Iqc:SpaSkin=Vue` 实测可回退官方皮肤，数据库无需改动；四个自建页在官方皮肤下资源 404。

> 说明：`apps/iqc` 自身类型检查 0 错误；vendored 官方基线仍有 22 处既有 `vue-tsc` 报错（`DefaultRow` 与页面具体类型不匹配等），按基线治理规则不得修改官方文件，故不纳入本次修复。`vite build` 不依赖类型检查结果，已成功产出 `web/dist`。

## 6. 回滚

现场紧急回退只改配置 `Iqc:SpaSkin=Vue` 并重启进程，不换发布包、不动数据库。官方皮肤能打开基础后台，但不含 IQC 四个运维页；代码回退则 revert 本批提交并重建 `dist`，数据库结构无需变化。
