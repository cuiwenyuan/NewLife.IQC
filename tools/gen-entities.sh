#!/bin/bash
# 实体生成脚本 —— 用仓库钉死的 xcode 版本，把 Model.xml 生成到对应的实体工程目录
#
# 解决两个问题（2026-12-01）：
#   1. 版本不一样：xcodetool 从「全局工具」改为「仓库内工具清单」(.config/dotnet-tools.json)，
#      版本号随代码走版本控制，rollForward=false 不会自动往上漂；换机器先 dotnet tool restore。
#   2. 自动归到对应工程：目录写死在本脚本里，不用人记得 cd 到哪儿。
#
# 用法：
#   bash tools/gen-entities.sh              # 生成 + 报告改动 + 编译
#   bash tools/gen-entities.sh --check      # 只校验「生成物是否与 Model.xml 同步」，有差异即失败（CI / 提交前）
#   bash tools/gen-entities.sh --no-build   # 生成但不编译
#
# 退出码：0 成功（--check 下 = 无差异）；1 失败；2 生成结果与仓库不一致（--check）
#
# 为什么需要 --check：生成器版本变化会静默改写全部实体（实测 1201 版把 Convert.ToString 换成
# value?.ToString() ?? ""，约 50 文件 1300 行）。这类漂移必须显式暴露，不能混在业务提交里。

set -uo pipefail

cd "$(dirname "$0")/.."
ROOT="$(pwd)"

# ★ 生成落点：生成物与手写区同处这一个工程目录，靠命名区分（详见 Doc/03 §5）
ENTITY_DIR="src/NewLife.IQC/NewLife.IQC.Entities"
MODEL="$ENTITY_DIR/Model.xml"
MANIFEST=".config/dotnet-tools.json"

CHECK=0
DO_BUILD=1
for arg in "$@"; do
    case "$arg" in
        --check)    CHECK=1 ;;
        --no-build) DO_BUILD=0 ;;
        -h|--help)  awk 'NR>1 && /^#/ { sub(/^# ?/, ""); print; next } NR>1 { exit }' "$0"; exit 0 ;;
        *) echo "未知参数：$arg（可用：--check / --no-build / --help）" >&2; exit 1 ;;
    esac
done

if [ ! -f "$MODEL" ]; then
    echo "找不到数据模型单一事实源：$MODEL" >&2
    echo "若目录被移动过，请同步修改本脚本的 ENTITY_DIR —— 生成落点必须由脚本指定，不能靠人 cd。" >&2
    exit 1
fi

if [ ! -f "$MANIFEST" ]; then
    echo "找不到工具清单：$MANIFEST" >&2
    echo "修复：dotnet new tool-manifest && dotnet tool install xcodetool --version <当前生成物的产出者版本>" >&2
    exit 1
fi

# 钉死版本：从清单里读出来显示，避免「我这儿生成的和别人的不一样」
# 清单是多行 JSON，先定位 "xcodetool" 块再取紧随其后的 version
PINNED="$(grep -A4 '"xcodetool"' "$MANIFEST" | sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' | head -1)"
echo "== xcodetool 钉死版本：${PINNED:-（未能从清单解析）}"

# 恢复本地工具（幂等；首次或换机器时按清单装回钉死版本）
if ! dotnet tool restore --tool-manifest "$MANIFEST" >/dev/null 2>&1; then
    echo "dotnet tool restore 失败，请检查网络或 NuGet 源" >&2
    exit 1
fi

echo "== 生成落点：$ENTITY_DIR"
echo "== 数据模型：$MODEL"

cd "$ENTITY_DIR" || exit 1
if ! dotnet xcode Model.xml; then
    echo "生成失败" >&2
    exit 1
fi
cd "$ROOT" || exit 1

# 只关心「生成物」的改动，用来判断是否漂移。
# 生成物 = ENTITY_DIR 顶层的 *.cs 与 Model.htm；手写区（Audit/ State/ Relations/ Fields/ Config/）
# 都在子目录里。因此按「相对路径不含 /」过滤，再排除顶层唯一的手写文件 SystemWebCompat.cs。
# ★ 2026-12-01 修正两点：
#   ① 原先是 `git status -- "$ENTITY_DIR"`，把新增的手写文件/目录也算成漂移，
#      造成「只是加了一个手写类，--check 就报不同步」；
#   ② 改用 pathspec 里的 `*` 也不行 —— git 的 pathspec 通配符会跨目录匹配（实测），
#      所以只能拿到列表后自己过滤。
generated_changes() {
    git status --porcelain -- "$ENTITY_DIR" 2>/dev/null | while IFS= read -r line; do
        rel="${line:3}"
        rel="${rel#"$ENTITY_DIR"/}"
        case "$rel" in
            */*) continue ;;            # 子目录 = 手写区（Fields/ Queries/ Audit/ State/ Relations/ Config/）
            SystemWebCompat.cs) continue ;;  # 顶层手写文件（System.Web 垫片）
            *.csproj) continue ;;       # 工程文件由人维护（包版本/注释），不是生成物
            *.Biz.cs) continue ;;       # 业务区：生成器只在缺失时创建，之后由人维护（手写 Search 等）
        esac
        printf '%s\n' "$line"
    done
}

CHANGED="$(generated_changes)"
if [ -z "$CHANGED" ]; then
    echo
    echo "== 生成结果与仓库一致，无改动"
else
    echo
    echo "== 生成物有改动："
    echo "$CHANGED" | sed 's/^/   /'
    echo
    echo "   ★ 若改动面远超本次 Model.xml 的修改范围（例如全部实体都被改写），"
    echo "     大概率是生成器版本变了。请单独开一次提交，并在提交信息里写明新旧版本。"
fi

if [ "$CHECK" = "1" ]; then
    if [ -n "$CHANGED" ]; then
        echo
        echo "== --check 失败：生成物与 Model.xml 不同步（或生成器版本漂移）" >&2
        exit 2
    fi
    echo "== --check 通过"
    exit 0
fi

if [ "$DO_BUILD" = "1" ]; then
    echo
    echo "== 编译校验"
    if ! dotnet build "src/NewLife.IQC/NewLife.IQC.sln" -v q --nologo; then
        echo "编译失败" >&2
        exit 1
    fi
fi

echo
echo "== 完成。生成物与手写区同在 $ENTITY_DIR —— 手写区（Audit/ State/ Relations/ SystemWebCompat.cs）不会被覆盖。"
