# NewLife.Cube 官方 Issue 草稿（v1.1，2026-12-02）

> 用途：向 https://github.com/NewLifeX/NewLife.Cube 提交的 Issue 草稿。
> 建议提交语言：中文。内容已按官方仓库现有 issue 风格组织（环境 → 现象 → 根因 → 期望）。

> **v1.1 状态更新（2026-12-02 晚，官方稳定版发布后）**：
> - **Issue 2（/Notify/ 404）已解决**——`Cube.Vue 1.1.2026.1202` 已含白名单修复且兼容 XCode 12.4，**无需提交**，本节仅留档。
> - **Issue 1 的核心诉求已解决**——官方 1.1.0 增加了菜单外链支持（`NewWindow=1` 新窗口、绝对 URL 整页跳转，见皮肤 JS `ZNe`/`df` 决策函数）。提交前建议把 Issue 1 降级为**文档补充建议**：官方《PERM-菜单系统.md》未记载 API 版外链菜单行为（`NewWindow` 字段在 API 版重新生效、绝对 URL 判定规则 `/^(https?:)?\/\//i`），可提 PR 补文档；另可建议支持「相对 URL + 整页跳转」以免硬编码主机地址（当前生产菜单必须写死绝对 URL，换域名要改数据）。
> - **Issue 1 已无提交必要（2026-12-06）**：本项目改用 `NewLife.IQC.CubeSkin` 自建皮肤承载运维页、菜单直达（原四个，现五个，见《21》），
>   不再依赖「非实体控制器能否从 SPA 菜单打开」这条能力。若仍要与官方沟通，只剩「API 版 `NewWindow`/绝对 URL 外链行为未进文档」这一条补充建议。
> - Issue 2 与 Issue 1 相互独立；历史草稿正文保留在下方供参考，**不要再按此复现问题**（环境已升到 `Cube 6.17.2026.1202` + `Cube.Vue 1.1.2026.1202`）。

---

## Issue 1：WebAPI 模式下，非实体控制器的自定义页面无法从 SPA 菜单打开（"接口型控制器"提示）

### 建议标题

```
[Cube.Vue] WebAPI 模式下，非实体控制器自定义页面无法从菜单打开：显示"该页面是接口型控制器，没有列表页与表单页"，且无任何整页跳转/外链机制
```

### 标签建议

`bug`（或 `enhancement`，取决于官方定调——当前行为是有意设计，但缺少替代机制）

### 正文

#### 环境

- NewLife.Cube `6.16.2026.1128-beta0715` + NewLife.Cube.Vue `1.0.2026.1128-beta0715`（同批安装）
- NewLife.Core `12.1.2026.1201` + NewLife.XCode `12.4.2026.1201`
- .NET 8，WebAPI 模式（`UseCube()` + SPA 皮肤，非 MVC/layui）
- 操作系统：Windows 10/11，浏览器 Chrome

#### 现象

从 MVC 版迁移到 WebAPI 版后，原来放在自定义 Area 下的非实体控制器页面（`Controller.Index()` 用 `Content()` 直出自包含 HTML 的运维页，例如数据拉取、批量绑定等后台工具页）无法从 Cube 后台打开。点击菜单后 SPA 显示提示页：

> 该页面是接口型控制器，没有列表页与表单页。请在接口文档或自定义页面中使用。

#### 根因（已实证排查）

1. **菜单点击是纯前端路由**：Cube.Vue SPA 点击菜单走 vue-router 前端导航，不向服务器发任何 HTTP 请求；SPA 未注册该路径的视图，落到自动页面引擎的兜底分支。
2. **自动页面引擎的判定**：皮肤向控制器请求元数据端点失败（`metaMissing === true`）后渲染 `autoPage.noEntityPage` 提示（可在 `CubeTable-*.js` chunk 中确认），不会向后端发起页面请求。
3. **无外链逃逸通道**：
   - 皮肤 JS 中不存在对菜单 Url 以 `http` 开头时的整页跳转分支（已排查主 chunk 与全部 44 个懒加载 chunk，无 `startsWith("http")` / `window.open` / 菜单项 `RouterLink` 外链处理）；
   - `Menu.NewWindow` 字段仅 MVC 版外壳（layui / ACE）使用（见《PERM-菜单系统.md》7.6 节："NewWindow 菜单直接新窗口打开"仅描述 MVC 版行为），API 版 Vue 皮肤未引用该字段；
   - 把菜单 `Url` 改成绝对 URL 也无法触发整页导航（同上，前端路由无匹配）。
4. **视图注册表编译期定死**：皮肤 SPA 视图经 `import.meta.glob` 编译进 NuGet 包（DLL 嵌入资源 `NewLife.Cube.Vue.wwwroot.assets.*`），宿主项目无法注入新的 `views/{area}/{controller}/index.vue`——除非 fork 皮肤仓库自行构建 NuGet。

#### 影响

对从 MVC 切换到 WebAPI 的存量项目，所有"非实体控制器"的自定义后台页（自包含 HTML 运维工具、Razor 自定义页）都失去菜单入口，只能靠浏览器地址栏直达 + 收藏，管理员体验断裂。目前只能把页面搬到业务前端（魔方以外的 SPA）或 fork Cube.Vue 自建 NuGet，前者违背"后台运维功能收口在 Cube 后台"的初衷，后者与官方发版节奏绑死。

#### 期望（任一即可解决）

1. **菜单外链支持**：SPA 菜单渲染时，当 `Url` 以 `http(s)://` 开头，或 `NewWindow = true` 时，点击菜单执行整页导航（`window.open` / `location.href`）而非前端路由。这与 MVC 版外壳行为对齐，改动小。
2. **或：项目级自定义页面机制**：支持宿主项目在不 fork 皮肤 NuGet 的前提下注册自定义 SPA 页面/路由（例如约定宿主 wwwroot 下的视图目录、或运行时下发路由注册信息）。官方 `cube-add-page` 技能文档描述的 `apps/{app}/src/views/{area}/{controller}/index.vue` 约定目前只在皮肤源码仓库内有效。
3. **或：文档明确说明**此类页面的官方推荐形态与入口方案（当前《PERM-菜单系统》《DATA-控制器扩展》等文档未覆盖 WebAPI 模式下非实体页面的入口问题）。

#### 复现步骤

1. WebAPI 模式起一个 Cube 项目，任意 Area 下建 `Controller`（非 `EntityController`），`Index()` 返回 `Content("<h1>hello</h1>", "text/html")`，控制器打 `[Menu(...)]`；
2. 确认菜单注册成功且角色已授权；
3. 后台点击该菜单 → 显示"接口型控制器"提示，无法到达页面；
4. `Menu.NewWindow = true` → 行为不变；
5. 地址栏整页直达 `/Area/Controller` → 页面可正常打开（服务端路由与认证均正常，问题仅在 SPA 菜单层）。

---

## Issue 2：Cube.Vue 皮肤 axios 拦截器 URL 白名单缺少 `/Notify/`，站内信接口全部 404

### 建议标题

```
[Cube.Vue] axios 拦截器 URL 白名单缺少 /Notify/，通知中心页面所有请求被错误加 /api 前缀导致 404（已随 1202-beta0426 修复，请发布与 XCode 12.4 兼容的稳定版）
```

### 标签建议

`bug` / `fixed`（若官方确认 1202-beta0426 已含修复，本 issue 可改为请求稳定版发布）

### 正文

#### 环境

- NewLife.Cube.Vue `1.0.2026.1128-beta0715`（含该 bug 的版本）
- NewLife.Cube `6.16.2026.1128-beta0715` + NewLife.Core `12.1.2026.1201` + NewLife.XCode `12.4.2026.1201`（当前绑定组合）
- WebAPI 模式

#### 现象

打开 Cube 后台通知中心（站内信）后，浏览器控制台出现成串 404：所有请求打到了 `/api/Notify/*`，而通知中心控制器实际路由为 `/Notify/*`（非 `/api` 前缀），页面完全不可用。

#### 根因

皮肤 axios 封装对请求路径做统一 `/api` 前缀处理，白名单（豁免加前缀的路径前缀列表）为：

```js
["/Auth/", "/Sso/", "/Mfa/", "/OAuth/", "/Ai/"]
```

缺少 `"/Notify/"`，导致通知中心的 `/Notify/...` 请求被错误改写为 `/api/Notify/...`。

#### 修复情况确认

`NewLife.Cube.Vue 1.0.2026.1202-beta0426` 已包含 `/Notify/` 白名单修复——**但该版本与 XCode 12.4 存在版本绑定冲突（钉了旧版 XCode），在当前 Core 12.1 + XCode 12.4 的绑定组合下无法升级**。

#### 请求

1. 确认 `/Notify/` 白名单修复已随 `1202-beta0426` 发布；
2. **请发布与 XCode 12.4 兼容的 Cube / Cube.Vue 稳定版**，使使用新绑定组合的项目可以升级拿到该修复（当前稳定版 `1030` 与 XCode 12.4 不兼容，beta 版存在绑定冲突，只能等待）。

#### 复现步骤

1. WebAPI 模式起项目（上述版本组合），登录后台；
2. 打开通知中心菜单 → 控制台 `/api/Notify/...` 全部 404；
3. 直接请求 `/Notify/...`（如改本地 hosts 或临时改代码验证）→ 接口正常返回。
