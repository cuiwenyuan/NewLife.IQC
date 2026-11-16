import http from './http';
import type {
  DraftResultDto,
  InspectionOrderListItemDto,
  InspectionOrderQueryDto,
  InspectionOrderSubmitDto,
  OrderSubmitResultDto,
  PagedResult,
} from '../types/api';

/** POST /api/inspection-order —— 提交检验单（含逐件值），服务端运行三级判定并落库。 */
export async function submitInspectionOrder(
  dto: InspectionOrderSubmitDto,
): Promise<OrderSubmitResultDto> {
  const resp = await http.post<OrderSubmitResultDto>('/inspection-order', dto);
  return resp.data;
}

/** GET /api/inspection-order —— 查询检验单列表（四维筛选 + 分页，按创建时间倒序）。 */
export async function getInspectionOrders(
  query: InspectionOrderQueryDto = {},
): Promise<PagedResult<InspectionOrderListItemDto>> {
  const resp = await http.get<PagedResult<InspectionOrderListItemDto>>('/inspection-order', { params: query });
  return resp.data;
}

/** POST /api/inspection-order/draft —— 中途存草稿（落库但不运行判定，状态置 Draft）。 */
export async function saveDraft(
  dto: InspectionOrderSubmitDto,
): Promise<DraftResultDto> {
  const resp = await http.post<DraftResultDto>('/inspection-order/draft', dto);
  return resp.data;
}

/** GET /api/inspection-order/{id} —— 检验单详情（含逐项/逐件），供续录回填。 */
export async function getInspectionOrder(
  id: number,
): Promise<InspectionOrderSubmitDto> {
  const resp = await http.get<InspectionOrderSubmitDto>(`/inspection-order/${id}`);
  return resp.data;
}

/** DELETE /api/inspection-order/{id} —— 删除草稿（仅 Status=Draft 可删）。 */
export async function deleteDraft(id: number): Promise<void> {
  await http.delete(`/inspection-order/${id}`);
}
