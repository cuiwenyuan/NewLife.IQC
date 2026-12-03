/**
 * 尺寸基础设置工具函数测试：常用公差 → 上下偏差换算。
 *
 * 背景：公差换算写错（尤其百分比按标准值换算）会让超差判定失真，
 * 界面不会报错，只是悄悄把不合格判成合格 —— 必须单测钉死。
 */
import { describe, expect, it } from 'vitest';
import { DIMENSION_EQUIPMENTS, DIMENSION_TOLERANCES, toleranceToDeviations } from '../utils/dimension';

describe('toleranceToDeviations', () => {
  it('绝对公差 ±0.02 与标准值无关，上下偏差对称', () => {
    expect(toleranceToDeviations('±0.02', 10)).toEqual({ upper: 0.02, lower: 0.02 });
    expect(toleranceToDeviations('±0.02', 0)).toEqual({ upper: 0.02, lower: 0.02 });
  });

  it('百分比公差按标准值换算：±5% × 标准值 10 → 0.5', () => {
    expect(toleranceToDeviations('±5%', 10)).toEqual({ upper: 0.5, lower: 0.5 });
  });

  it('百分比公差 ±10% × 标准值 12.34 → 1.234', () => {
    expect(toleranceToDeviations('±10%', 12.34)).toEqual({ upper: 1.234, lower: 1.234 });
  });

  it('标准值为 0 或缺省时百分比公差得 0（不产生 NaN）', () => {
    expect(toleranceToDeviations('±5%', 0)).toEqual({ upper: 0, lower: 0 });
    expect(toleranceToDeviations('±10%', Number.NaN)).toEqual({ upper: 0, lower: 0 });
  });

  it('浮点尾巴被 round4 收敛：±1% × 0.3 → 0.003', () => {
    expect(toleranceToDeviations('±1%', 0.3)).toEqual({ upper: 0.003, lower: 0.003 });
  });

  it('缺少 ± 前缀 / 空串 / null 一律返回 null，不覆盖原有输入', () => {
    expect(toleranceToDeviations('0.02', 10)).toBeNull();
    expect(toleranceToDeviations('', 10)).toBeNull();
    expect(toleranceToDeviations(null as unknown as string, 10)).toBeNull();
  });

  it('± 后非数字或为负返回 null', () => {
    expect(toleranceToDeviations('±abc', 10)).toBeNull();
    expect(toleranceToDeviations('±-0.5', 10)).toBeNull();
  });

  it('手工输入的同格式文本（±0.15）也能解析 —— 支持 allow-create', () => {
    expect(toleranceToDeviations('±0.15', 5)).toEqual({ upper: 0.15, lower: 0.15 });
  });
});

describe('预设清单与模板一致', () => {
  it('公差预设 9 项，含 6 个绝对 + 3 个百分比', () => {
    expect(DIMENSION_TOLERANCES).toHaveLength(9);
    expect(DIMENSION_TOLERANCES.filter((t) => t.percent)).toHaveLength(3);
  });

  it('检具预设与确认清单一致（11 项，含「投影仪」，另允许 allow-create 手工输入）', () => {
    expect(DIMENSION_EQUIPMENTS).toHaveLength(11);
    expect(DIMENSION_EQUIPMENTS).toContain('卡尺');
    expect(DIMENSION_EQUIPMENTS).toContain('投影仪');
    expect(DIMENSION_EQUIPMENTS).not.toContain('其它');
  });
});
