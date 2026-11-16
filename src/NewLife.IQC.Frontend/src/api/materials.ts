import request from './http';
import type { MaterialSummaryDto } from '../types/api';

/** GET /api/materials —— 物料主数据列表（启用项，支持关键字模糊匹配）。 */
export function getMaterials(keyword?: string): Promise<MaterialSummaryDto[]> {
  return request.get('/api/materials', { params: keyword ? { keyword } : {} });
}
