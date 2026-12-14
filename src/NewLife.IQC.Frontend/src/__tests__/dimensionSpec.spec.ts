/**
 * 料号页「尺寸规格」抽屉的提交逻辑（Doc/14 §7）。
 *
 * 重点不是界面而是「保存什么」：`Quick` 是整批全有或全无，
 * 把没填全的行一起提交会让整批 400 —— 所以「改动行识别」与「缺项拦截」必须钉死。
 */
import { describe, expect, it } from 'vitest';
import {
  buildBaseline,
  buildQuickPayload,
  dirtySpecRows,
  limitsOf,
  specRowLabel,
  specSignature,
} from '../utils/dimensionSpec';
import type { DimensionSpecMaintenanceRowDto } from '../types/api';

function row(over: Partial<DimensionSpecMaintenanceRowDto> = {}): DimensionSpecMaintenanceRowDto {
  return {
    inspectItemCode: 'D-LEN',
    itemName: '长度',
    inTemplate: true,
    configured: true,
    enable: true,
    stdValue: 100,
    upperDeviation: 0.2,
    lowerDeviation: -0.2,
    upperLimit: 100.2,
    lowerLimit: 99.8,
    unit: 'mm',
    decimalPlaces: 2,
    equipment: '游标卡尺',
    referenceValue: null,
    ...over,
  };
}

describe('specSignature / dirtySpecRows', () => {
  it('加载后未改动 → 没有脏行', () => {
    const rows = [row(), row({ inspectItemCode: 'D-WID', itemName: '宽度', stdValue: 50 })];
    const baseline = buildBaseline(rows);
    expect(dirtySpecRows(rows, baseline)).toHaveLength(0);
  });

  it('只改标准值也算改动，且只有该行进脏行列表', () => {
    const rows = [row(), row({ inspectItemCode: 'D-WID', itemName: '宽度', stdValue: 50 })];
    const baseline = buildBaseline(rows);
    rows[0]!.stdValue = 100.5;
    const dirty = dirtySpecRows(rows, baseline);
    expect(dirty).toHaveLength(1);
    expect(dirty[0]!.inspectItemCode).toBe('D-LEN');
  });

  it('未配行（全空）不算改动，填了标准值才算', () => {
    const pending = row({ inspectItemCode: 'D-THK', stdValue: null, upperDeviation: null, lowerDeviation: null, upperLimit: null, lowerLimit: null, unit: null, decimalPlaces: null, configured: false });
    const rows = [pending];
    const baseline = buildBaseline(rows);
    expect(dirtySpecRows(rows, baseline)).toHaveLength(0);

    pending.stdValue = 3;
    expect(dirtySpecRows(rows, baseline)).toHaveLength(1);
  });

  it('签名忽略与提交无关的字段（上下限快照、配置标记）', () => {
    const a = row();
    const b = row({ upperLimit: 999, lowerLimit: 0, configured: false, enable: false });
    expect(specSignature(a)).toBe(specSignature(b));
  });

  it('无快照的料号（第一次载入）任一行都算脏——按空串比较不抛异常', () => {
    const rows = [row()];
    expect(dirtySpecRows(rows, {})).toHaveLength(1);
  });
});

describe('buildQuickPayload', () => {
  it('只提交改动行：未改的行不进请求（避免整批校验被无关行拖累）', () => {
    const rows = [row(), row({ inspectItemCode: 'D-WID', itemName: '宽度', stdValue: 50 })];
    const baseline = buildBaseline(rows);
    rows[1]!.stdValue = 51;

    const payload = buildQuickPayload(rows, baseline);
    expect(payload.errors).toHaveLength(0);
    expect(payload.rows).toHaveLength(1);
    expect(payload.rows[0]).toMatchObject({
      inspectItemCode: 'D-WID',
      stdValue: 51,
      upperDeviation: 0.2,
      lowerDeviation: -0.2,
      unit: 'mm',
      decimalPlaces: 2,
      equipment: '游标卡尺',
    });
  });

  it('缺标准值 → 拦下并给出可定位的提示，一行都不提交', () => {
    const rows = [row({ stdValue: null })];
    const baseline = buildBaseline([row()]);

    const payload = buildQuickPayload(rows, baseline);
    expect(payload.rows).toHaveLength(0);
    expect(payload.errors[0]).toContain('D-LEN（长度）');
    expect(payload.errors[0]).toContain('标准值');
  });

  it('缺任一侧偏差 → 拦下（服务端换算上下限需要两侧）', () => {
    const rows = [row({ upperDeviation: null })];
    const baseline = buildBaseline([row()]);

    const payload = buildQuickPayload(rows, baseline);
    expect(payload.rows).toHaveLength(0);
    expect(payload.errors[0]).toContain('上偏差与下偏差');
  });

  it('模板外行也能改值，提示里标注来源', () => {
    const base = row({ inTemplate: false });
    const rows = [row({ inTemplate: false, stdValue: 88 })];
    const baseline = buildBaseline([base]);

    const payload = buildQuickPayload(rows, baseline);
    expect(payload.rows).toHaveLength(1);
    expect(specRowLabel(rows[0]!)).toContain('模板外');
  });

  it('单位/检具被清空时不提交空串，交服务端回落原值或字典默认', () => {
    const rows = [row({ unit: null, equipment: null, stdValue: 12 })];
    const baseline = buildBaseline([row()]);

    const payload = buildQuickPayload(rows, baseline);
    expect(payload.rows[0]!.unit).toBeUndefined();
    expect(payload.rows[0]!.equipment).toBeUndefined();
  });
});

describe('limitsOf', () => {
  it('标准值 + 偏差推算区间，收敛浮点尾巴', () => {
    expect(limitsOf(row({ stdValue: 49.9, upperDeviation: 0.1, lowerDeviation: -0.1 }))).toEqual({
      upper: 50,
      lower: 49.8,
    });
  });

  it('任一侧缺值返回 null（界面显示 —，不显示 0 冒充结果）', () => {
    expect(limitsOf(row({ upperDeviation: null }))).toBeNull();
    expect(limitsOf(row({ stdValue: null }))).toBeNull();
  });
});
