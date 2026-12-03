/**
 * 尺寸 / 测量（Dimension）的基础设置：常用公差与检具预设。
 *
 * 来源 2026-12-03 用户确认的测量检验项目基础清单：
 *   公差范围：±0.01，±0.02，±0.03，±0.13，±0.15，±0.26，±10%，±5%，±1%（及其它可输入）
 *   检具：卡尺 / 内径千分尺 / 外径千分尺 / 高度尺 / 塞规 / 螺纹规 / 塞尺 / 电容表 / 电阻表 / 线圈仪 / 投影仪
 *
 * 同日迁移脚本 31 号：旧「项目名 × 检具」测量检验项（IT-DIM-10..20 等）软删，
 * 按新检具清单以新编码段 IT-DIM-30..41 重建 12 条并并入通用默认方案；
 * 本清单的下拉预设与库内字典保持同口径（公差仍由方案明细/尺寸规格按料号逐项填）。
 *
 * 抽成常量 + 纯函数是为了能单测：公差换算写错（尤其百分比）会让超差判定失真，
 * 界面不会报错，只是悄悄把不合格判成合格。
 */

/** 常用公差预设。`percent: true` 表示按标准值的百分比换算成上下偏差。 */
export interface DimensionTolerance {
  label: string;
  /** 偏差量：绝对公差时就是 ±值；百分比公差时是小数比例（±10% → 0.1）。 */
  value: number;
  percent?: boolean;
}

/** 模板定义的公差范围下拉（另允许手工输入任意值，由选择器的 allow-create 承担）。 */
export const DIMENSION_TOLERANCES: DimensionTolerance[] = [
  { label: '±0.01', value: 0.01 },
  { label: '±0.02', value: 0.02 },
  { label: '±0.03', value: 0.03 },
  { label: '±0.13', value: 0.13 },
  { label: '±0.15', value: 0.15 },
  { label: '±0.26', value: 0.26 },
  { label: '±1%', value: 0.01, percent: true },
  { label: '±5%', value: 0.05, percent: true },
  { label: '±10%', value: 0.1, percent: true },
];

/** 模板定义的检具下拉（另允许手工输入其它检具）。 */
export const DIMENSION_EQUIPMENTS = [
  '卡尺',
  '内径千分尺',
  '外径千分尺',
  '高度尺',
  '塞规',
  '螺纹规',
  '塞尺',
  '电容表',
  '电阻表',
  '线圈仪',
  '投影仪',
];

/** 四舍五入到 4 位小数，避免 0.1+0.2 类浮点尾巴进判定。 */
function round4(n: number): number {
  return Math.round(n * 10000) / 10000;
}

/**
 * 把选中的公差标签换算成上下偏差（对称公差）。
 *
 * @param label  公差标签，如 `±0.02` 或 `±5%`；也接受手工输入的同格式文本
 * @param stdValue 标准值；百分比公差按它换算（标准值为 0 时百分比无意义，返回 0 偏差）
 * @returns 上下偏差；无法解析时返回 null（调用方保持原输入不动）
 */
export function toleranceToDeviations(
  label: string,
  stdValue: number,
): { upper: number; lower: number } | null {
  const text = (label ?? '').trim();
  if (!text.startsWith('±')) return null;

  const body = text.slice(1);
  const isPercent = body.endsWith('%');
  const numeric = Number(isPercent ? body.slice(0, -1) : body);
  if (!Number.isFinite(numeric) || numeric < 0) return null;

  const dev = isPercent ? round4((stdValue || 0) * (numeric / 100)) : round4(numeric);
  return { upper: dev, lower: dev };
}
