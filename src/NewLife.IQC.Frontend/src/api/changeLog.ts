import http from './http';
import type {
  ChangeLogItemDto,
  ChangeLogOptionsDto,
  ChangeLogQueryDto,
  PagedResult,
} from '../types/api';

/** GET /api/change-log —— 变更日志分页查询（FR-11；时间窗口默认近 7 天、上限 366 天）。 */
export async function getChangeLogs(
  query: ChangeLogQueryDto = {},
): Promise<PagedResult<ChangeLogItemDto>> {
  const resp = await http.get<PagedResult<ChangeLogItemDto>>('/change-log', { params: query });
  return resp.data;
}

/** GET /api/change-log/options —— 对象类型与留痕字段清单（页面下拉用）。 */
export async function getChangeLogOptions(): Promise<ChangeLogOptionsDto> {
  const resp = await http.get<ChangeLogOptionsDto>('/change-log/options');
  return resp.data;
}

/** GET /api/change-log/history —— 单对象历史（详情页追溯用）。 */
export async function getChangeLogHistory(
  objectType: string,
  objectID: string,
  take = 50,
): Promise<PagedResult<ChangeLogItemDto>> {
  const resp = await http.get<PagedResult<ChangeLogItemDto>>('/change-log/history', {
    params: { objectType, objectID, take },
  });
  return resp.data;
}
