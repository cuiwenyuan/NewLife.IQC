import http from './http';
import { downloadBlob, readBlobErrorMessage, resolveDownloadFileName } from './blobDownload';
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

/**
 * GET /api/inspection-order/export —— 按当前筛选导出多单 Excel 台账。
 * 与报告导出不同：台账是内部数据表（无水印，不含签核），单次上限 5000 行由后端约束。
 * 错误体也是 Blob，这里解出后端 ApiError.message 再交给调用方提示。
 */
export async function exportInspectionLedger(query: InspectionOrderQueryDto = {}): Promise<void> {
  try {
    const resp = await http.get('/inspection-order/export', {
      params: query,
      responseType: 'blob',
      suppressErrorMessage: true,
    });
    const fileName = resolveDownloadFileName(resp.headers['content-disposition'], 'IQC-检验台账.xlsx');
    downloadBlob(resp.data as Blob, fileName);
  } catch (error: any) {
    const status = error?.response?.status as number | undefined;
    const message = await readBlobErrorMessage(error?.response?.data, `导出台账失败（${status ?? 'ERR'}）`);
    const err = new Error(message) as Error & { status?: number };
    err.status = status;
    throw err;
  }
}
