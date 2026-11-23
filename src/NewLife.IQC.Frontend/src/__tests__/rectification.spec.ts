import { describe, expect, it } from 'vitest';
import {
  canRegisterRectification,
  isOverdue,
  pendingRectificationHint,
  rectificationStatusLabel,
  rectificationStatusTagType,
  summarizeRectifications,
  verifyResultLabel,
  verifyResultTagType,
} from '../utils/rectification';
import type { RectificationDto } from '../types/api';

/** 造一条整改记录，只覆盖用例关心的字段。 */
function rect(partial: Partial<RectificationDto> = {}): RectificationDto {
  return {
    id: 1,
    orderId: 10,
    orderNo: 'IQC-1',
    rcNumber: 'RC-1',
    rcLineNo: 1,
    supplierCode: 'S01',
    itemCode: 'M01',
    cause: '来料划伤',
    interimAction: null,
    longTermAction: null,
    owner: null,
    dueDate: null,
    status: 'Open',
    verifyBatchNo: null,
    verifyResult: 'Pending',
    verifyDate: null,
    verifyRemark: null,
    createUserName: null,
    createTime: '2026-11-23T10:00:00',
    updateUserName: null,
    updateTime: '2026-11-23T10:00:00',
    ...partial,
  };
}

describe('整改（C-10）展示逻辑', () => {
  it('只有拒收与让步接收的单据才允许新增整改', () => {
    expect(canRegisterRectification('Reject')).toBe(true);
    expect(canRegisterRectification('Concession')).toBe(true);
    expect(canRegisterRectification('Accept')).toBe(false);
    expect(canRegisterRectification('Pending')).toBe(false);
    expect(canRegisterRectification('')).toBe(false);
    expect(canRegisterRectification(null)).toBe(false);
    expect(canRegisterRectification(undefined)).toBe(false);
  });

  it('状态文案与配色：整改中提示色、已闭环成功色、未知值原样返回', () => {
    expect(rectificationStatusLabel('Open')).toBe('整改中');
    expect(rectificationStatusLabel('Closed')).toBe('已闭环');
    expect(rectificationStatusLabel('Weird')).toBe('Weird');
    expect(rectificationStatusLabel(null)).toBe('—');

    expect(rectificationStatusTagType('Open')).toBe('warning');
    expect(rectificationStatusTagType('Closed')).toBe('success');
    expect(rectificationStatusTagType(null)).toBe('info');
  });

  it('验证结论文案与配色：Fail 用危险色，Pending 保持中性', () => {
    expect(verifyResultLabel('Pending')).toBe('待验证');
    expect(verifyResultLabel('Pass')).toBe('验证通过');
    expect(verifyResultLabel('Fail')).toBe('验证不通过');
    expect(verifyResultLabel(null)).toBe('—');

    expect(verifyResultTagType('Pass')).toBe('success');
    expect(verifyResultTagType('Fail')).toBe('danger');
    expect(verifyResultTagType('Pending')).toBe('info');
  });

  it('逾期判定：只比日期、已闭环不算、今天到期不算', () => {
    const now = new Date(2026, 10, 23, 9, 0, 0); // 2026-11-23 09:00

    expect(isOverdue('2026-11-22T00:00:00', 'Open', now)).toBe(true);
    // 今天到期：当天上午不该标红
    expect(isOverdue('2026-11-23T00:00:00', 'Open', now)).toBe(false);
    expect(isOverdue('2026-11-24T00:00:00', 'Open', now)).toBe(false);
    // 已闭环不再算逾期（哪怕期限早就过了）
    expect(isOverdue('2026-11-01T00:00:00', 'Closed', now)).toBe(false);
    // 没填期限、日期非法
    expect(isOverdue(null, 'Open', now)).toBe(false);
    expect(isOverdue('not-a-date', 'Open', now)).toBe(false);
  });

  it('小结统计：整改中 / 已闭环 / 待验证分别计数', () => {
    const items = [
      rect({ id: 1, status: 'Open', verifyResult: 'Pending' }),
      rect({ id: 2, status: 'Open', verifyResult: 'Fail' }),
      rect({ id: 3, status: 'Closed', verifyResult: 'Pass' }),
    ];
    expect(summarizeRectifications(items)).toEqual({ total: 3, open: 2, closed: 1, pendingVerify: 1 });
    expect(summarizeRectifications([])).toEqual({ total: 0, open: 0, closed: 0, pendingVerify: 0 });
    expect(summarizeRectifications(null)).toEqual({ total: 0, open: 0, closed: 0, pendingVerify: 0 });
  });

  it('录入页横幅：全部闭环时不提示，有未闭环时带出条数与待验证数', () => {
    expect(pendingRectificationHint([])).toBeNull();
    expect(pendingRectificationHint(null)).toBeNull();
    // 全部闭环 → 不打扰
    expect(pendingRectificationHint([rect({ status: 'Closed', verifyResult: 'Pass' })])).toBeNull();

    const text = pendingRectificationHint([
      rect({ id: 1, status: 'Open', verifyResult: 'Pending' }),
      rect({ id: 2, status: 'Open', verifyResult: 'Fail' }),
      rect({ id: 3, status: 'Closed', verifyResult: 'Pass' }),
    ]);
    expect(text).toContain('2 条整改未闭环');
    expect(text).toContain('1 条还没做下批验证');
  });
});
