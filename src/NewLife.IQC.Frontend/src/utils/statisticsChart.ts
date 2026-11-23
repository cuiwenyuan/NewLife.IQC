import type { DefectCategoryStatDto, DefectParetoItemDto } from '../types/api';

/**
 * 统计看板的图形几何计算（纯函数，无 Vue 依赖）。
 *
 * 抽出来的原因：这些是纯数学（比例、累计、分界点），最容易被「看起来跑得通」的改动悄悄算错，
 * 但又不需要挂载组件就能验；页面只负责把结果摊到 SVG 上。
 */

/** 缺陷类别显示名（后端字典 Category 值 → 中文）。 */
export const CATEGORY_LABEL: Record<string, string> = {
  Visual: '外观',
  Dimension: '尺寸',
  Function: '性能',
  Material: '资料/材质',
  Unknown: '未归类',
};

/** 类别编码转显示名；未知编码原样返回，空值归「未归类」。 */
export function categoryLabel(code?: string | null): string {
  if (!code) return CATEGORY_LABEL.Unknown;
  return CATEGORY_LABEL[code] || code;
}

/** Pareto 单行的绘制坐标与配色判定。 */
export interface ParetoRow extends DefectParetoItemDto {
  /** 显示名（字典缺失时为编码）。 */
  name: string;
  /** 行顶部 y。 */
  y: number;
  /** 文字基线 y。 */
  textY: number;
  /** 条形起点 x。 */
  barX: number;
  /** 条形顶部 y。 */
  barY: number;
  /** 条形高度。 */
  barH: number;
  /** 条形宽度。 */
  barW: number;
  /** 是否属「关键少数」（累计到 80% 及之前）。 */
  vital: boolean;
}

/** Pareto 图整体几何。 */
export interface ParetoGeometry {
  W: number;
  H: number;
  rowH: number;
  /** 左侧名称列宽。 */
  nameW: number;
  /** 「件数 · 占比」列起点 x。 */
  countX: number;
  /** 累计占比列右边界 x。 */
  cumX: number;
  /** 条形最大可用宽度。 */
  barMax: number;
  items: ParetoRow[];
  /** 关键少数条数。 */
  vitalCount: number;
  /** 关键少数累计占比（0~1）。 */
  vitalCountRate: number;
}

/**
 * 计算缺陷类型 Pareto 的横向条形几何。
 *
 * 横向而不是竖向：缺陷名是中文、长度不一，竖排标签要么旋转要么截断；
 * 横向条左对齐名称、右侧直接写「件数 · 占比」，最右列写累计占比，
 * 一眼读完，也不需要再画一根累计折线。
 *
 * @param rows 后端已按件数降序返回的 Pareto 项（本函数不再排序，避免与后端口径分叉）。
 * @param width 画布宽度（viewBox 宽度）。
 * @returns 几何数据；无数据时返回 null，由页面显示空态。
 */
export function buildPareto(rows: DefectParetoItemDto[], width = 960): ParetoGeometry | null {
  if (!rows || rows.length === 0) return null;

  const rowH = 28;
  const padT = 4;
  const padB = 4;
  const nameW = 168; // 左侧缺陷名（右对齐贴近条形）
  const countW = 118; // 件数 + 单项占比
  const cumW = 92; // 累计占比（右对齐）
  const W = width;
  const H = padT + padB + rows.length * rowH;
  const barMax = Math.max(120, W - nameW - countW - cumW - 16);
  const max = Math.max(1, ...rows.map((r) => r.count));

  // 「关键少数」= 累计占比首次达到 80% 的那一项及其之前的所有项（帕累托本意：
  // 跨过 80% 的那一类本身也算在少数里，否则会把「压垮曲线的那一类」排除在外）
  let cut = rows.length - 1;
  const reach = rows.findIndex((r) => r.cumulativeShare >= 0.8 - 1e-9);
  if (reach >= 0) cut = reach;

  const items: ParetoRow[] = rows.map((r, i) => {
    const y = padT + i * rowH;
    return {
      ...r,
      name: r.defectName || r.defectCode,
      y,
      textY: y + rowH / 2,
      barX: nameW,
      barY: y + 7,
      barH: rowH - 14,
      barW: Math.max(2, (barMax * r.count) / max),
      vital: i <= cut,
    };
  });

  return {
    W,
    H,
    rowH,
    nameW,
    countX: nameW + barMax + 10,
    cumX: W - 6,
    barMax,
    items,
    vitalCount: cut + 1,
    vitalCountRate: items[cut]?.cumulativeShare ?? 1,
  };
}

/** 类别分布的一行。 */
export interface CategoryBar extends DefectCategoryStatDto {
  /** 中文显示名。 */
  label: string;
  /** 占全部已分类记录的比例 0~1。 */
  percent: number;
}

/**
 * 计算类别分布的短条比例。
 *
 * @param rows 后端按件数降序返回的类别项。
 * @returns 总数与逐行比例；无数据时 rows 为空数组。
 */
export function buildCategoryBars(rows: DefectCategoryStatDto[]): { total: number; rows: CategoryBar[] } {
  const list = rows ?? [];
  const total = list.reduce((s, r) => s + r.count, 0);
  return {
    total,
    rows: list.map((r) => ({
      ...r,
      label: categoryLabel(r.category),
      percent: total > 0 ? r.count / total : 0,
    })),
  };
}
