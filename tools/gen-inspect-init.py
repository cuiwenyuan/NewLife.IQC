#!/usr/bin/env python3
"""组装基础数据初始化脚本（检验项/方案/明细/检具/缺陷）：过滤 sqlcmd 消息行，按语句块分桶，拼头尾注释。

用法：python tools/gen-inspect-init.py <body.txt> <out.sql>
body.txt 由 sqlcmd -i tools/gen-inspect-source.sql -o 生成（UTF-8），五个结果集依序输出。
语句是多行文本（IF 行 + INSERT 各行），以 "IF NOT EXISTS (SELECT 1 FROM <表名>" 行起始、
直到下一条 IF 行前为同一语句块——分桶必须整块搬运，否则 INSERT 部分会丢失。
"""
import re
import sys

MSG = re.compile(r"^\((\d+) rows? affected\)|^-----")

# 段定义：标题、语句首行前缀（按最长匹配优先，防 IQC_InspectPlan 吞掉 IQC_InspectPlanLine）
SECTIONS = [
    ("1. 检验项目字典 IQC_InspectItem（{n} 条）", "IF NOT EXISTS (SELECT 1 FROM IQC_InspectItem "),
    ("2. 检验方案模板 IQC_InspectPlan（{n} 条）", "IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlan WHERE"),
    ("3. 方案明细 IQC_InspectPlanLine（{n} 行；PlanId 按 PlanCode 动态解析）", "IF NOT EXISTS (SELECT 1 FROM IQC_InspectPlanLine"),
    ("4. 检具台账预置 IQC_Gauge（{n} 条；来源《IQC检验模板.xls》F152A1 检具下拉，类型级台账）", "IF NOT EXISTS (SELECT 1 FROM IQC_Gauge"),
    ("5. 缺陷类型字典 IQC_Defect（{n} 条；与 19 号脚本预置同源）", "IF NOT EXISTS (SELECT 1 FROM IQC_Defect"),
]


def main():
    body_path, out_path = sys.argv[1:3]
    with open(body_path, encoding="utf-8-sig") as f:
        lines = [ln.rstrip() for ln in f]

    # 切语句块：IF 行起、直到下一条 IF 行前为一块
    blocks = []
    cur = None
    for ln in lines:
        if not ln.strip() or MSG.match(ln):
            continue
        if ln.startswith("IF NOT EXISTS (SELECT 1 FROM "):
            if cur:
                blocks.append(cur)
            cur = [ln]
        elif cur is not None:
            cur.append(ln)
    if cur:
        blocks.append(cur)

    buckets = {prefix: [] for _, prefix in SECTIONS}
    for block in blocks:
        for _, prefix in SECTIONS:
            if block[0].startswith(prefix):
                buckets[prefix].append(block)
                break

    counts = {prefix: len(b) for prefix, b in buckets.items()}

    parts = []
    parts.append("""-- ============================================================================
-- 34 · 基础数据初始化脚本（从开发库与《IQC检验模板.xls》抽离生成）
-- 生成器：tools/gen-inspect-init.sh（tools/gen-inspect-source.sql 在 SQL 端拼 INSERT 文本）
-- 数据截至 2026-12-04；范围：检验项目 {i} 条、方案模板 {p} 条、方案明细 {l} 行、检具台账 {g} 条、缺陷字典 {d} 条
-- 幂等：按自然键防重——检验项 InspectItemCode、方案 PlanCode、明细 (PlanCode, InspectItemCode)、
--       检具 GaugeCode、缺陷 DefectCode；重复执行全部跳过，只补缺失行。
--       明细的 PlanId 经 PlanCode 动态解析，Id 漂移无影响。冒烟测试数据（PLAN-MSMOKE%）
--       与历史软删数据已排除。
-- 审计列：INSERT 省略 Create*/Update* 8 列，落库走列 DEFAULT（Doc/14 §9.7）；
--       兼容列显式给值（Enable=1、Enabled=1、Deleted=0），见 Doc/14 §11。
-- 执行：sqlcmd -S . -E -d IQC -f 65001 -i Doc/sql/34-inspect-item-and-plan-init.sql
--   ⚠️ 必须带 -f 65001（本文件为无 BOM UTF-8，sqlcmd 15 默认 ANSI(GBK) 会静默不执行）。
--   ⚠️ Git Bash 下用相对路径（含 -o 输出路径），不要写 C:\\ 开头的 Windows 绝对路径。
-- ============================================================================

SET XACT_ABORT ON;
BEGIN TRAN;
""".format(i=counts[SECTIONS[0][1]], p=counts[SECTIONS[1][1]],
           l=counts[SECTIONS[2][1]], g=counts[SECTIONS[3][1]],
           d=counts[SECTIONS[4][1]]))

    for title, prefix in SECTIONS:
        n = counts[prefix]
        parts.append("")
        parts.append("-- ---------------------------------------------------------------------------")
        parts.append("-- " + title.format(n=n))
        parts.append("-- ---------------------------------------------------------------------------")
        for block in buckets[prefix]:
            parts.extend(block)

    parts.append("")
    parts.append("COMMIT TRAN;")
    parts.append(
        "PRINT N'34 号脚本执行完成：检验项 {i} / 方案 {p} / 明细 {l} / 检具 {g} / 缺陷 {d}（幂等防重，重复执行只补缺失）。';".format(
            i=counts[SECTIONS[0][1]], p=counts[SECTIONS[1][1]],
            l=counts[SECTIONS[2][1]], g=counts[SECTIONS[3][1]],
            d=counts[SECTIONS[4][1]]))

    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(parts) + "\n")

    # 段计数校验：任何一段为 0 都说明分桶/生成出了问题，直接失败而不是产出残缺脚本
    if any(c == 0 for c in counts.values()):
        sys.exit("分桶异常，存在空段：{}".format(counts))


if __name__ == "__main__":
    main()
