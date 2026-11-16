import http from './http';
import type { InspectPlanDto } from '../types/api';

/** GET /api/inspect-plan?material=... —— 获取物料默认已发布方案的适用项（预载默认勾选项）。 */
export async function getInspectPlan(material: string): Promise<InspectPlanDto> {
  const resp = await http.get<InspectPlanDto>('/inspect-plan', { params: { material } });
  return resp.data;
}
