# 官方前端基座来源与升级约定

本目录的 `web/` 与 `packages/cube/` **不是本项目原创**，是 [`NewLifeX/NewLife.Cube`](https://github.com/NewLifeX/NewLife.Cube) 仓库官方 Vue 皮肤源码的 vendored 副本。本文记录它从哪来、对应哪个版本、怎么升级。

> ⚠️ **注意辨仓库**：官方还有 `NewLifeX/NewLife.CubeVue`，那是上一代 Vue2 皮肤，不兼容。本项目用的是主仓库 `NewLife.Cube/NewLife.Cube.Vue/web/`（Vue3 + Element Plus，元数据驱动微前端），NuGet 包叫 `NewLife.Cube.Vue`。

## 当前基线

| 项 | 值 |
|---|---|
| 上游仓库 | `NewLifeX/NewLife.Cube` |
| 分支 / commit | `master` / `79f852ba0b453138e214642214352f6e7673f2f9` |
| commit 时间 | 2026-12-02T23:43:25Z |
| `web/` 子树 | `NewLife.Cube.Vue/web/`（tree `5673f9d63ea32c084e860e50edd56f53f98f1ec3`） |
| `packages/cube/` 子树 | `packages/cube/`（tree `4078b86ccbb36fcbe8ec3d554ad30cd43b051f67`） |
| 对应 NuGet | `NewLife.Cube.Vue 1.1.2026.1202` + `NewLife.Cube 6.17.2026.1202` |
| 拉取日期 | 2026-12-06 |

基线清单：`upstream-manifest.json`。当前校验 535 个官方文件，5 个定制文件跳过。上游 `.env` 未随参考仓库入库，已从清单移除，避免误报漂移。

## 本项目对这些文件的定制

这 5 个文件**故意偏离上游**，升级时不能覆盖：

| 文件 | 定制内容 |
|---|---|
| `.gitignore` | 删掉官方忽略 `dist` 的行，让构建产物入库（`dotnet build` 不依赖 Node） |
| `vite.config.ts` | `outDir: 'dist'`、`sourcemap: false`、开发代理指向 IQC 后端 `5131` |
| `configs/config.ts` | 页脚「IQC 来料检验管理系统 © 2026」、logo 用 `BASE_URL` 拼 `favicon.ico` |
| `configs/microAppConfig.json` | 追加 `iqc` 微应用注册 |
| `public/favicon.ico` | 项目自有图标 |

另外 `web/apps/iqc/`（本项目四页 + 公共代码）、`web/dist/`（构建产物）是本项目新增，上游没有，升级时同样不动。`web/.env.development` 也保持上游字节不变（它在基线清单内）；本地要代理到别的后端端口时设 `VITE_API_TARGET`，不要改这个文件。

仓库根目录的 `package.json` / `pnpm-workspace.yaml` / `pnpm-lock.yaml` 来自 EFBM 参考仓库的工作区骨架，只改了包名与说明，不参与官方文件校验。首次构建前先 `pnpm install --frozen-lockfile`；若 pnpm 的供应链发布时间策略拦住 2026-12-05/06 发布的间接依赖，加 `--config.minimumReleaseAge=0`。

## 版本绑定规则（重要）

**后端 NuGet 升级时必须同步检查前端基座。** 绑定组合见 README：Core / XCode / Cube / Cube.Vue / Agent / AI 必须同批升降；现在把前端基线也算进去：

1. 升级 `NewLife.Cube` / `NewLife.Cube.Vue` 等包时，同步查上游仓库 `NewLife.Cube.Vue/web/` 在该版本 tag 附近的提交；
2. 若上游 `core/` 或 `packages/cube/` 有变（meta 结构、工具栏渲染、权限协议尤其敏感），先按下面流程更新基座并重建 dist；
3. 两边必须**同一批提交**落地。只升 NuGet 不升基座 = 静默分叉。

## 检查是否漂移

```bash
bash tools/check-skin-base.sh
```

不联网，纯本地比对官方文件的 `git hash-object` 与 `upstream-manifest.json`。退出码 `0` = 基座干净，`2` = 官方文件被改/丢失，`3` = 基线清单异常。

## 升级流程

```bash
# 1. 先看上游改了什么（只列 web/ 与 packages/cube/ 的变更）
bash tools/update-skin-base.sh --dry-run <上游commit或tag>

# 2. 确认改动可接受后执行覆盖（自动跳过上面 5 个定制文件与 apps/iqc、dist）
bash tools/update-skin-base.sh <上游commit或tag>

# 3. 重建产物（前端 dist → .NET 嵌入资源）
cd src/NewLife.IQC/NewLife.IQC.CubeSkin
pnpm --config.verifyDepsBeforeRun=false --filter @newlifex/cube build
pnpm --config.verifyDepsBeforeRun=false --filter ./web build
cd ../.. && dotnet build src/NewLife.IQC/NewLife.IQC.sln

# 4. 门禁 + 浏览器抽查四页（渲染层必须人工过一遍）
bash tools/check-skin-base.sh
dotnet test src/NewLife.IQC/NewLife.IQC.Tests/NewLife.IQC.Tests.csproj
```

脚本会重写 `upstream-manifest.json` 的 commit 与哈希基线；同步更新本文件的“当前基线”表和 NuGet 版本号，然后一起提交。

## 为什么不用 git submodule

官方源码与主仓库同库，且本项目已把官方文件入库、改过 `vite.config.ts` / `.gitignore`、dist 也入库。切 submodule 要处理定制文件的覆盖层，收益不抵折腾。当前用“基线清单 + 覆盖脚本 + 本地校验”是更轻量的等价方案。
