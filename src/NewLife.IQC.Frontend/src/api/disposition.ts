import http from './http';
import type { DispositionReviewDto, DispositionResultDto } from '../types/api';

/** 提交处置/审核结论（FR-06/FR-07，独立审核动作，对应 Doc/09 决策 A）。 */
export async function reviewDisposition(orderId: number, dto: DispositionReviewDto): Promise<DispositionResultDto> {
  const resp = await http.post<DispositionResultDto>(`/inspection-order/${orderId}/disposition`, dto);
  return resp.data;
}
