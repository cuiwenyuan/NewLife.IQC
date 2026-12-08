import type { RectificationDto, RectificationStatus, RectificationVerifyResult } from '../types/api';

/**
 * 整改（C-10）的展示与派生逻辑。
 *
 * 抽成纯函数是为了能单测：这里的判断（能否新增、逾期、统计）如果写错，
 * 界面会给出错误入口或错误数字，但不报错，最难发现。
 *
 * 注意：业务规则（只能挂不合格单、验证必须给批号、闭环后不可改）在后端
 * `RectificationService`，前端**不复制**这些校验，只是不把明显无意义的入口摆出来。
 */

/** 状态中文名。后端 Store 的是 Open / Closed 两个值。 */
export const RECT_STATUS_LABEL: Record<RectificationStatus, string> = {
  Open: '整改中',
  Closed: '已闭环',
};

/** 验证结论中文名。Pending 表示还没做「下批验证」。 */
export const VERIFY_RESULT_LABEL: Record<RectificationVerifyResult, string> = {
  Pending: '待验证',
  Pass: '验证通过',
  Fail: '验证不通过',
};

/** 允许新增整改的整批结论：接收的单子没有整改对象。 */
const REGISTRABLE_DISPOSITIONS = ['Reject', 'Concession'];

/**
 * 该单能否新增整改记录。
 * 与后端 `RectificationService.Save` 的判定一致，但前端只用来决定按钮是否出现。
 */
export function canRegisterRectification(disposition?: string | null): boolean {
  return !!disposition && REGISTRABLE_DISPOSITIONS.includes(disposition);
}

/** 状态文案，未知值原样返回，避免出现空白单元格。 */
export function rectificationStatusLabel(status?: string | null): string {
  if (!status) return '—';
  return RECT_STATUS_LABEL[status as RectificationStatus] ?? status;
}

/** 验证结论文案。 */
export function verifyResultLabel(result?: string | null): string {
  if (!result) return '—';
  return VERIFY_RESULT_LABEL[result as RectificationVerifyResult] ?? result;
}

/** 状态标签配色：整改中提示、已闭环成功。 */
export function rectificationStatusTagType(status?: string | null): 'success' | 'warning' | 'info' {
  if (status === 'Closed') return 'success';
  if (status === 'Open') return 'warning';
  return 'info';
}

/** 验证结论标签配色：Fail 用危险色，避免和「待验证」混在一起。 */
export function verifyResultTagType(result?: string | null): 'success' | 'danger' | 'info' {
  if (result === 'Pass') return 'success';
  if (result === 'Fail') return 'danger';
  return 'info';
}

/**
 * 是否已逾期：有期限、未闭环、期限早于今天。
 * 只比日期部分，避免「今天下午到期」在上午就被标红。
 */
export function isOverdue(dueDate?: string | null, status?: string | null, now: Date = new Date()): boolean {
  if (!dueDate || status === 'Closed') return false;
  const due = new Date(dueDate);
  if (Number.isNaN(due.getTime())) return false;
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
  const dueDay = new Date(due.getFullYear(), due.getMonth(), due.getDate());
  return dueDay.getTime() < today.getTime();
}

/** 抽屉顶部的小结：整批几条、还差几条没验证。 */
export interface RectificationSummary {
  total: number;
  open: number;
  closed: number;
  pendingVerify: number;
}

export function summarizeRectifications(items: RectificationDto[] | null | undefined): RectificationSummary {
  const list = items ?? [];
  let open = 0;
  let closed = 0;
  let pendingVerify = 0;
  for (const item of list) {
    if (item.status === 'Closed') closed++;
    else open++;
    if (item.verifyResult === 'Pending') pendingVerify++;
  }
  return { total: list.length, open, closed, pendingVerify };
}

/**
 * 复检 / 继续检验页顶部的提示语。
 * 返回 null 表示不需要提示（没有未闭环整改），调用方就不用渲染横幅。
 */
export function pendingRectificationHint(items: RectificationDto[] | null | undefined): string | null {
  const list = (items ?? []).filter((x) => x.status !== 'Closed');
  if (!list.length) return null;
  const pending = list.filter((x) => x.verifyResult === 'Pending').length;
  const tail = pending > 0 ? `，其中 ${pending} 条还没做下批验证` : '';
  return `上一批有 ${list.length} 条整改未闭环${tail}。本批检验完成后请在「检验单查询 → 整改」登记验证结论。`;
}
