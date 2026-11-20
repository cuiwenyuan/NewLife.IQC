import http from './http';
import type { WorkbenchSummaryDto } from '../types/api';

/**
 * GET /api/workbench/summary —— 工作台汇总数字（待检 / 检验中 / 草稿 / 待审核 / 本周不合格 / 待发送报告）。
 * 明细列表不单独开接口，复用 GET /api/inspection-order?status=…，避免两套筛选口径。
 */
export async function getWorkbenchSummary(): Promise<WorkbenchSummaryDto> {
  const resp = await http.get<WorkbenchSummaryDto>('/workbench/summary');
  return resp.data;
}
