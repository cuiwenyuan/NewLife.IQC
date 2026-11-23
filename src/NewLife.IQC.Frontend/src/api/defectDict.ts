import http from './http';
import type { DefectDictItemDto } from '../types/api';

/**
 * GET /api/defect-dict —— 启用的缺陷类型列表（录入页「不合格处理」下拉）。
 *
 * 字典在魔方后台维护（基础数据 → 缺陷类型字典），业务侧只读；后端只返回启用项，
 * 停用类型不再出现在下拉里，但历史单据上的 DefectCode 不受影响。
 * 无数据时后端返回空数组而不是 404，下拉为空即提示去后台维护。
 */
export async function getDefectDict(category?: string): Promise<DefectDictItemDto[]> {
  const resp = await http.get<DefectDictItemDto[]>('/defect-dict', {
    params: category ? { category } : {},
  });
  return resp.data;
}
