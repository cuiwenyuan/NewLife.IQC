/**
 * 料号页「尺寸规格」抽屉的纯逻辑（Doc/14 §7）。
 *
 * 抽出来的原因：这个抽屉的核心风险不是界面，而是「保存什么」——
 * 就地补录端点 `Quick` 是整批全有或全无，把未填全的行一起提交会让整批 400。
 * 所以「哪些行改了」「提交什么值」必须能单测钉死，不能埋在组件里靠人工点。
 */
import type { DimensionSpecMaintenanceRowDto, DimensionSpecQuickRowDto } from '../types/api';

/** 抽屉里可直接编辑的数值字段（上下限由标准值 + 偏差推算，不给手工录入，避免两套口径打架）。 */
export type SpecNumericField = 'stdValue' | 'upperDeviation' | 'lowerDeviation';

/** 行的加载快照表（inspectItemCode → 签名）。 */
export type SpecBaseline = Record<string, string>;

/** 一行可编辑值的签名：只取会提交给后端的字段，比较即得「是否改过」。 */
export function specSignature(row: DimensionSpecMaintenanceRowDto): string {
  return JSON.stringify([
    row.stdValue ?? null,
    row.upperDeviation ?? null,
    row.lowerDeviation ?? null,
    row.unit ?? null,
    row.decimalPlaces ?? null,
    row.equipment ?? null,
    row.referenceValue ?? null,
  ]);
}

/** 记录加载时的快照，供之后判断改动行。 */
export function buildBaseline(rows: DimensionSpecMaintenanceRowDto[]): SpecBaseline {
  const baseline: SpecBaseline = {};
  for (const row of rows) baseline[row.inspectItemCode] = specSignature(row);
  return baseline;
}

/** 取改动过的行（未配行只要填了任一值也会进来，交给提交前校验兜住缺项）。 */
export function dirtySpecRows(rows: DimensionSpecMaintenanceRowDto[], baseline: SpecBaseline): DimensionSpecMaintenanceRowDto[] {
  return rows.filter((row) => specSignature(row) !== (baseline[row.inspectItemCode] ?? ''));
}

/** 行的可读标签（校验提示里要能直接找到是哪一行）。 */
export function specRowLabel(row: DimensionSpecMaintenanceRowDto): string {
  const name = row.itemName && row.itemName !== row.inspectItemCode ? `${row.inspectItemCode}（${row.itemName}）` : row.inspectItemCode;
  return row.inTemplate ? name : `${name}·模板外`;
}

/** 按标准值与上下偏差推算的验收区间（与服务端 ApplyValues 同算法，仅用于预览）。 */
export function limitsOf(row: DimensionSpecMaintenanceRowDto): { upper: number; lower: number } | null {
  if (row.stdValue == null || row.upperDeviation == null || row.lowerDeviation == null) return null;
  return {
    upper: round4(row.stdValue + row.upperDeviation),
    lower: round4(row.stdValue + row.lowerDeviation),
  };
}

/** 提交前的校验结果。 */
export interface SpecPayloadResult {
  /** 待提交的行（只含改动行）。 */
  rows: DimensionSpecQuickRowDto[];
  /** 校验失败原因；非空则一行都不提交。 */
  errors: string[];
}

/**
 * 由「当前行 + 加载快照」产出 Quick 请求行。
 *
 * 只提交改动行：`Quick` 对整批做全有或全无校验，提交未填全的行会让整批 400；
 * 同时保留每行原单位/小数位/检具，避免用户只改标准值却把从别处带下来的属性抹掉。
 */
export function buildQuickPayload(rows: DimensionSpecMaintenanceRowDto[], baseline: SpecBaseline): SpecPayloadResult {
  const errors: string[] = [];
  const picked: DimensionSpecQuickRowDto[] = [];

  for (const row of dirtySpecRows(rows, baseline)) {
    const label = specRowLabel(row);
    if (row.stdValue == null) {
      errors.push(`${label}：请填写标准值（查图纸）`);
      continue;
    }
    if (row.upperDeviation == null || row.lowerDeviation == null) {
      errors.push(`${label}：请同时填写上偏差与下偏差`);
      continue;
    }

    picked.push({
      inspectItemCode: row.inspectItemCode,
      stdValue: row.stdValue,
      upperDeviation: row.upperDeviation,
      lowerDeviation: row.lowerDeviation,
      unit: row.unit ?? undefined,
      decimalPlaces: row.decimalPlaces ?? undefined,
      equipment: row.equipment ?? undefined,
      referenceValue: row.referenceValue ?? undefined,
    });
  }

  return { rows: picked, errors };
}

/** 四舍五入到 4 位，收敛浮点尾巴（0.1 + 0.2 之类）。 */
function round4(value: number): number {
  return Math.round(value * 10000) / 10000;
}
