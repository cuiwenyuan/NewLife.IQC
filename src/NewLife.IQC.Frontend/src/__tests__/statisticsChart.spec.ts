import { describe, expect, it } from 'vitest';
import type { DefectCategoryStatDto, DefectParetoItemDto } from '../types/api';
import { buildCategoryBars, buildPareto, categoryLabel } from '../utils/statisticsChart';

/** 造一条 Pareto 项（后端已降序并算好占比，这里只补几何要用的字段）。 */
function row(code: string, count: number, share: number, cumulativeShare: number, name?: string): DefectParetoItemDto {
  return { defectCode: code, defectName: name ?? code, category: 'Visual', count, share, cumulativeShare };
}

describe('统计看板几何：缺陷类型 Pareto', () => {
  it('无数据时返回 null，交给页面显示空态', () => {
    expect(buildPareto([])).toBeNull();
  });

  it('累计占比首次达到 80% 的那一类算进关键少数（含跨线项）', () => {
    // 50% / 累计 50%；30% / 累计 80%（正是跨线那一类）；20% / 累计 100%
    const g = buildPareto([row('A', 5, 0.5, 0.5), row('B', 3, 0.3, 0.8), row('C', 2, 0.2, 1)]);

    expect(g).not.toBeNull();
    expect(g!.vitalCount).toBe(2); // A + B，跨线的 B 必须算进来
    expect(g!.vitalCountRate).toBe(0.8);
    expect(g!.items.map((e) => e.vital)).toEqual([true, true, false]);
  });

  it('若没有任何一类累计到 80%，则全部视为关键少数', () => {
    // 两类各 30%、累计最多 60%
    const g = buildPareto([row('A', 3, 0.3, 0.3), row('B', 3, 0.3, 0.6)]);

    expect(g!.vitalCount).toBe(2);
    expect(g!.vitalCountRate).toBe(0.6);
  });

  it('条形宽度按件数等比缩放，最大项占满可用宽度', () => {
    const g = buildPareto([row('A', 8, 0.8, 0.8), row('B', 2, 0.2, 1)]);

    expect(g!.items[0].barW).toBeCloseTo(g!.barMax, 6);
    expect(g!.items[1].barW).toBeCloseTo(g!.barMax * 0.25, 6);
  });

  it('字典缺失时显示名回落为编码，不出现空白行', () => {
    const g = buildPareto([row('SCR', 1, 1, 1, '')]);

    expect(g!.items[0].name).toBe('SCR');
  });

  it('行高随条数增长，保证每条都有独立的一行', () => {
    const two = buildPareto([row('A', 1, 0.5, 0.5), row('B', 1, 0.5, 1)]);
    const three = buildPareto([row('A', 1, 0.3, 0.3), row('B', 1, 0.3, 0.6), row('C', 1, 0.4, 1)]);

    expect(three!.H - two!.H).toBe(three!.rowH);
  });
});

describe('统计看板几何：缺陷类别分布', () => {
  it('按总数折算占比，未归类显示为中文', () => {
    const rows: DefectCategoryStatDto[] = [
      { category: 'Visual', count: 6 },
      { category: 'Dimension', count: 3 },
      { category: 'Unknown', count: 1 },
    ];

    const result = buildCategoryBars(rows);

    expect(result.total).toBe(10);
    expect(result.rows.map((e) => e.label)).toEqual(['外观', '尺寸', '未归类']);
    expect(result.rows[0].percent).toBeCloseTo(0.6, 6);
  });

  it('总数为 0 时不除零，占比一律 0', () => {
    const result = buildCategoryBars([{ category: 'Visual', count: 0 }]);

    expect(result.total).toBe(0);
    expect(result.rows[0].percent).toBe(0);
  });

  it('未知类别编码原样显示，空类别归「未归类」', () => {
    expect(categoryLabel('Welding')).toBe('Welding');
    expect(categoryLabel(null)).toBe('未归类');
    expect(categoryLabel('')).toBe('未归类');
  });
});
