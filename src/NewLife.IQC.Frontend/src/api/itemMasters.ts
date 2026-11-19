import request from './http';
import type { ItemMasterSummaryDto } from '../types/api';

/**
 * GET /api/item-masters —— 物料主数据列表（启用项，支持关键字模糊匹配）。
 * 注意：路径不要再写 `/api` 前缀，axios 实例的 baseURL 已经是 `/api`（见 http.ts），
 * 否则会拼成 `/api/api/item-masters` 而 404。
 * 必须取 resp.data：axios 返回的是 AxiosResponse 包装对象，直接返回它会让调用方
 * 把 { data, status, statusText, headers, config, request } 当成数组遍历（表现为 6 条 undefined）。
 */
export async function getItemMasters(keyword?: string): Promise<ItemMasterSummaryDto[]> {
  const resp = await request.get<ItemMasterSummaryDto[]>('/item-masters', {
    params: keyword ? { keyword } : {},
  });
  return resp.data;
}
