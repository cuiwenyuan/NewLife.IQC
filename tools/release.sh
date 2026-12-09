#!/bin/bash
# IQC 发布打包脚本 —— 推送 tag 或 GitHub Actions 手动触发时由 release.yml 调用
#
# 版本号遵循 NewLife 正式版规则：主版本.子版本.年.月日（月不补零，如 2026-11-30 -> 2026.1130）
# 用法：bash tools/release.sh [版本号]（缺省 = Web csproj 主.次 + 当天 年.月日）
# 产物（publish/ 下）：
#   iqc-<版本>-web-win-x64-fdd.zip               Web 后端，框架依赖版
#   iqc-<版本>-web-win-x64-selfcontained.zip     Web 后端，自包含版
#   iqc-<版本>-syncagent-win-x64-fdd.zip         SyncAgent，框架依赖版
#   iqc-<版本>-syncagent-win-x64-selfcontained.zip SyncAgent，自包含版
#   iqc-<版本>-frontend-dist.zip                 Vue3 前端静态站点
#   SHA256SUMS.txt / release-notes.md

set -euo pipefail
cd "$(dirname "$0")/.."
ROOT="$(pwd)"

CSPROJ="src/NewLife.IQC/NewLife.IQC.Web/NewLife.IQC.Web.csproj"
# 版本号以 csproj 为唯一事实源：5 个工程已统一，发布前按 NewLife 规则改好即可。
# 不在脚本里用 `date +%-m%-d` 拼日期——月日拼接在 12 月 1 日会得到 "121"（歧义），必须写 1201。
FULL="$(sed -n 's:.*<Version>\([^<]*\)</Version>.*:\1:p' "$CSPROJ" | head -1)"
if [ -z "$FULL" ]; then
    echo "无法从 $CSPROJ 读取版本号" >&2
    exit 1
fi

if [ $# -ge 1 ]; then
    VERSION="$1"
else
    VERSION="$FULL"
fi

case "$VERSION" in
    [0-9]*.[0-9]*.[0-9][0-9][0-9][0-9].[0-9]*) ;;
    *)
        echo "版本号 $VERSION 不符合 NewLife 规则（主.次.年.月日，如 1.0.2026.1130）" >&2
        exit 1
        ;;
esac

echo "==> 发布版本: ${VERSION}"

STAGING="publish/.staging-$(date +%Y%m%d%H%M%S)"
WEB_FDD="$STAGING/web-fdd"
WEB_SC="$STAGING/web-selfcontained"
AGENT_FDD="$STAGING/syncagent-fdd"
AGENT_SC="$STAGING/syncagent-selfcontained"
FRONTEND="$STAGING/frontend"

mkdir -p publish "$STAGING" "$FRONTEND"
rm -f publish/*.zip publish/SHA256SUMS.txt publish/release-notes.md

write_start_web_cmd() {
    cat > "$1/start-web.cmd" <<'EOF'
@echo off
cd /d "%~dp0"
set ASPNETCORE_ENVIRONMENT=Production
rem 默认只监听本机；内网其他机器访问时用 start-web.cmd --urls http://0.0.0.0:5131（后面的参数覆盖前者）
if exist "NewLife.IQC.Web.exe" (
  "NewLife.IQC.Web.exe" --urls http://localhost:5131 %*
) else (
  dotnet "NewLife.IQC.Web.dll" --urls http://localhost:5131 %*
)
EOF
}

write_start_agent_cmd() {
    cat > "$1/start-syncagent.cmd" <<'EOF'
@echo off
cd /d "%~dp0"
if exist "NewLife.IQC.SyncAgent.exe" (
  "NewLife.IQC.SyncAgent.exe" %*
) else (
  dotnet "NewLife.IQC.SyncAgent.dll" %*
)
EOF
}

package_zip() {
    local src="$1"
    local out="$2"
    rm -f "$out"
    python3 - "$src" "$out" <<'PY'
import os, sys, zipfile
src, out = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as z:
    for root, _, files in os.walk(src):
        for name in files:
            full = os.path.join(root, name)
            z.write(full, os.path.relpath(full, src))
PY
    echo "包: $out ($(du -h "$out" | cut -f1))"
}

publish_dotnet() {
    local project="$1"
    local runtime="$2"
    local selfcontained="$3"
    local output="$4"
    dotnet publish "$project" -c Release -r "$runtime" --self-contained "$selfcontained" -o "$output" \
        -p:Version="$VERSION" -p:AssemblyVersion="$VERSION" -p:FileVersion="$VERSION" -v q --nologo
}

# ★ 两种形态都必须有 apphost（NewLife.IQC.Web.exe / NewLife.IQC.SyncAgent.exe），包括框架依赖版：
#   -r 发布时 SDK 一定产出 apphost，它只有 ~150KB、不含运行时，启动时找机器上已装的 .NET 8 ——
#   这正是「框架依赖」的定义，和「有没有 exe」无关。
# 绝不能像以前那样 rm 掉：
#   ① Web 包内的 web.config 是 SDK 按 apphost 生成的（processPath=".\NewLife.IQC.Web.exe"），
#      exe 没了 IIS 直接 500.19/500.30，且和 start-web.cmd 的 exe 优先分支自相矛盾；
#   ② SyncAgent 是控制台程序，没有 exe 只能 `dotnet xxx.dll` 跑，服务安装/进程名管理都别扭。
assert_apphost() {
    local exe="$1"
    [ -f "$exe" ] || {
        echo "错误：发布产物缺少 apphost：$exe" >&2
        echo "      （若 csproj 里设了 UseAppHost=false 或 publish 未带 -r，请先修正）" >&2
        exit 1
    }
}

# ★ 环境名钉进包内 web.config（2026-12-09 拍板，见 Doc/12 §4.5.2）：
#   包里的 web.config 由 Microsoft.NET.Sdk.Publish 的 _TransformWebConfig 在每次 publish 时重新生成，
#   内容只有三件事：handlers 注册 ANCM V2、processPath 指 apphost、hostingModel=inprocess ——
#   不含 <environmentVariables>。于是「站点跑在哪个环境」只由服务器侧决定（机器级
#   ASPNETCORE_ENVIRONMENT / DOTNET_ENVIRONMENT、IIS 应用池变量）；那台机器若为别的应用设过
#   Development，本站点会跟着加载 appsettings.Development.json（那份把外部接口 IP 白名单关掉了），
#   而除 /health 之外没有任何地方看得出来。这里只钉环境名一条，绝不写连接串/Token ——
#   密钥不进包，留在服务器侧 web.config 或应用池变量（Doc/12 §4.5.3）。
pin_web_config_environment() {
    local config="$1"
    local key="ASPNETCORE_ENVIRONMENT"
    [ -f "$config" ] || {
        echo "错误：发布产物缺少 web.config：$config" >&2
        exit 1
    }
    python3 - "$config" <<'PY'
import re, sys

path = sys.argv[1]
# 用 utf-8（非 utf-8-sig）且 newline='' 读写：BOM 作为 U+FEFF、行尾 CRLF 都原样保留，
# 注入后文件的编码与行尾与注入前逐字节一致，只有新增的那几行不同。
with open(path, encoding='utf-8', newline='') as f:
    text = f.read()

name = 'ASPNETCORE_ENVIRONMENT'
if name in text:
    print(f'    {path}: 已含 {name}，跳过（幂等）')
    sys.exit(0)

crlf = '\r\n' if '\r\n' in text else '\n'
line = f'<environmentVariable name="{name}" value="Production" />'
env_block = (f'        <environmentVariables>{crlf}'
             f'          {line}{crlf}'
             f'        </environmentVariables>{crlf}      ')

if '<environmentVariables>' in text:
    # 已经手写过 environmentVariables（只有别的键）：插到它内部第一行，不动别人的键
    updated = text.replace('<environmentVariables>',
                           f'<environmentVariables>{crlf}          ' + line, 1)
elif re.search(r'<aspNetCore\b[^>]*?/>', text):
    # SDK 默认形态是自闭合：展开成带子节点的写法
    match = re.search(r'<aspNetCore\b[^>]*?/>', text)
    head = match.group(0)[:-2].rstrip() + '>'
    updated = (text[:match.start()] + head + crlf + env_block
               + '</aspNetCore>' + text[match.end():])
elif '</aspNetCore>' in text:
    # 非自闭合：直接插到闭合标签之前
    updated = text.replace('</aspNetCore>', env_block + '</aspNetCore>', 1)
else:
    print(f'错误：{path} 里找不到 <aspNetCore> 节点，无法写入环境名', file=sys.stderr)
    sys.exit(1)

with open(path, 'w', encoding='utf-8', newline='') as f:
    f.write(updated)
print(f'    {path}: 已写入 {name}=Production')
PY
    # 写完立刻自检：注入失败必须让发版停下，不能出一个「环境不可知」的包。
    grep -q "name=\"$key\" value=\"Production\"" "$config" || {
        echo "错误：web.config 未能钉住 $key=Production：$config" >&2
        exit 1
    }
}

echo "==> [1/5] Web 后端（win-x64，框架依赖）"
publish_dotnet "src/NewLife.IQC/NewLife.IQC.Web/NewLife.IQC.Web.csproj" win-x64 false "$WEB_FDD"
assert_apphost "$WEB_FDD/NewLife.IQC.Web.exe"
write_start_web_cmd "$WEB_FDD"
pin_web_config_environment "$WEB_FDD/web.config"
package_zip "$WEB_FDD" "publish/iqc-${VERSION}-web-win-x64-fdd.zip"

echo "==> [2/5] Web 后端（win-x64，自包含）"
publish_dotnet "src/NewLife.IQC/NewLife.IQC.Web/NewLife.IQC.Web.csproj" win-x64 true "$WEB_SC"
assert_apphost "$WEB_SC/NewLife.IQC.Web.exe"
write_start_web_cmd "$WEB_SC"
pin_web_config_environment "$WEB_SC/web.config"
package_zip "$WEB_SC" "publish/iqc-${VERSION}-web-win-x64-selfcontained.zip"

echo "==> [3/5] SyncAgent（win-x64，框架依赖）"
publish_dotnet "src/NewLife.IQC.SyncAgent/NewLife.IQC.SyncAgent.csproj" win-x64 false "$AGENT_FDD"
assert_apphost "$AGENT_FDD/NewLife.IQC.SyncAgent.exe"
write_start_agent_cmd "$AGENT_FDD"
package_zip "$AGENT_FDD" "publish/iqc-${VERSION}-syncagent-win-x64-fdd.zip"

echo "==> [4/5] SyncAgent（win-x64，自包含）"
publish_dotnet "src/NewLife.IQC.SyncAgent/NewLife.IQC.SyncAgent.csproj" win-x64 true "$AGENT_SC"
assert_apphost "$AGENT_SC/NewLife.IQC.SyncAgent.exe"
write_start_agent_cmd "$AGENT_SC"
package_zip "$AGENT_SC" "publish/iqc-${VERSION}-syncagent-win-x64-selfcontained.zip"

echo "==> [5/5] 前端 dist"
cd src/NewLife.IQC.Frontend
if [ "${CI:-}" = "true" ]; then
    [ -d node_modules ] || npm ci
else
    # 本地环境用 install 修复可能缺失的 rollup/esbuild 可选依赖；不使用会批量删除 node_modules 的 npm ci
    npm install --no-audit --no-fund
fi
# 直接构建到暂存目录并强制清空：vite.config.ts 里 emptyOutDir:false 是给日常开发用的
#（本环境 safe-delete 会拦截 vite 的 rmSync），若沿用本地 dist 会把历次旧构建一并打进发布包。
npm run build -- --outDir "$ROOT/$FRONTEND" --emptyOutDir
cd ../..
package_zip "$FRONTEND" "publish/iqc-${VERSION}-frontend-dist.zip"

echo "==> 生成校验和与发布说明"
cd publish
sha256sum *.zip > SHA256SUMS.txt
{
    echo "## IQC v${VERSION}"
    echo
    cat <<'EOF'
## 下载包说明

| 包 | 适用场景 |
| --- | --- |
| `iqc-版本-web-win-x64-fdd.zip` | Web 后端框架依赖版：包小，服务器需安装 ASP.NET Core 8 运行时 |
| `iqc-版本-web-win-x64-selfcontained.zip` | Web 后端自包含版：服务器无需安装 .NET 运行时 |
| `iqc-版本-syncagent-win-x64-fdd.zip` | SyncAgent 框架依赖版：部署在 ERP/OA 一侧，需 .NET 8 运行时 |
| `iqc-版本-syncagent-win-x64-selfcontained.zip` | SyncAgent 自包含版：ERP/OA 服务器无需安装 .NET 运行时 |
| `iqc-版本-frontend-dist.zip` | Vue3 前端静态站点，交给 Nginx / IIS 托管 |

## 部署要点

- 包内文件在压缩包根目录，解压到目标目录即可。
- 两个形态都带启动器 `NewLife.IQC.Web.exe` / `NewLife.IQC.SyncAgent.exe`（框架依赖版也一样——apphost 不含运行时，只是启动时找机器上已装的 .NET 8）。`start-*.cmd` 与 IIS 的 `web.config` 都按 exe 启动；`dotnet NewLife.IQC.Web.dll` 是等价回退写法。
- Web 包内 `web.config` 由发版脚本钉住 `ASPNETCORE_ENVIRONMENT=Production`（SDK 原本不生成该节点，不钉就取决于服务器环境变量）。**升级时不要拿它覆盖服务器上手工维护过的 web.config**——那会把站点侧的连接串 / Token / IP 白名单覆盖项一起冲掉，只替换程序文件与 DLL。
- 环境是否跑对，一条命令即可核对：`curl http://<站点>/health`，返回里的 `environment` 应为 `Production`。
- Web 包内 `start-web.cmd` 固定监听 `http://localhost:5131`；也可在 IIS / 反向代理后运行。
- SyncAgent 包内 `start-syncagent.cmd` 可直接启动；配置见 `Config/SyncAgent.config`。
- 后端不托管 SPA 静态文件，前端 `dist` 必须单独部署并反代 `/api`。
- 已有库升级必须按《12-生产部署清单》§1.2 的顺序执行增量迁移脚本（18→31、32→33、35→34），发布包不会自动改表。
- 生产上线前必须替换 OAuthApp.Secret、外部接口 Token、SMTP 密码等占位值。

## 校验和（SHA256）

```
EOF
    cat SHA256SUMS.txt
    echo '```'
} > release-notes.md

echo "==> 完成"
