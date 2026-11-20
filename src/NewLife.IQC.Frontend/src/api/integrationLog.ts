import http from './http';
import type {
  IntegrationLogDetailDto,
  IntegrationLogItemDto,
  IntegrationLogQueryDto,
  IntegrationLogReplayResultDto,
  PagedResult,
} from '../types/api';

/**
 * GET /api/integration-log —— 接口日志分页查询（FR-09-02，B1）。
 * 时间窗口默认近 7 天、上限 90 天；列表不含重放次数（重放链在详情里）。
 */
export async function getIntegrationLogs(
  query: IntegrationLogQueryDto = {},
): Promise<PagedResult<IntegrationLogItemDto>> {
  const resp = await http.get<PagedResult<IntegrationLogItemDto>>('/integration-log', { params: query });
  return resp.data;
}

/** GET /api/integration-log/{id} —— 单条日志详情 + 重放链。 */
export async function getIntegrationLogDetail(id: number): Promise<IntegrationLogDetailDto> {
  const resp = await http.get<IntegrationLogDetailDto>(`/integration-log/${id}`);
  return resp.data;
}

/**
 * POST /api/integration-log/{id}/replay —— 手工重放。
 * 服务端是进程内调用同一段 Service 代码（不走 HTTP 回环），业务规则不会被绕过；
 * 入参缺失/不支持该路径时返回 409（不可重放）。
 */
export async function replayIntegrationLog(id: number): Promise<IntegrationLogReplayResultDto> {
  const resp = await http.post<IntegrationLogReplayResultDto>(`/integration-log/${id}/replay`);
  return resp.data;
}
