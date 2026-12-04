#!/bin/bash
# 生成 Doc/sql/34-inspect-item-and-plan-init.sql —— 检验项目字典 + 检验方案模板初始化脚本
# 机制：tools/gen-inspect-source.sql 在 SQL Server 内拼接 INSERT 文本（转义/NULL/BIT 全在 SQL 端处理），
#       sqlcmd -i 读取 -o 输出 UTF-8 文件（stdout 重定向是控制台码页 GBK，必须用 -o）；
#       Python 过滤消息行并拼头尾注释。
# 产物：幂等 SQL（按 InspectItemCode / PlanCode / (PlanCode, InspectItemCode) 自然键防重）
# 用法：bash tools/gen-inspect-init.sh   （先 cd 仓库根目录；开发库 SQL Server 2008 R2）
set -euo pipefail
cd "$(dirname "$0")/.."

OUT="Doc/sql/34-inspect-item-and-plan-init.sql"
TMP=$(mktemp -d)

sqlcmd -S . -E -d IQC -f 65001 -i tools/gen-inspect-source.sql -o "$TMP/body.txt"

python tools/gen-inspect-init.py "$TMP/body.txt" "$OUT"

echo "==> 已生成 $OUT"
grep -c "IF NOT EXISTS" "$OUT" | xargs echo "幂等块数:"
