import http from './http';
import type {
  ItemMasterAdminBoardDto,
  ItemMasterSaveDto,
  OpsResponse,
  PlanBindingChangeDto,
} from '../types/api';

/**
 * 料号分类与模板维护（业务 SPA `/item-master`）。
 *
 * 端点来自自建运维页族 `/api/Basics/ItemMaster/*`：统一 `{ code, message, data }`，
 * 业务失败也是 200 + `code=400`（例如「外观检验模板必选」），所以每个方法都过一次 `unwrap`，
 * 让调用方只处理「成功值 / 异常」两种情况，不用到处判 code。
 */
function unwrap<T>(resp: OpsResponse<T>, fallback: string): T {
  if (resp && resp.code === 0) return resp.data as T;
  throw new Error(resp?.message || fallback);
}

/** 料号分页查询条件（全部可空，服务端默认第 1 页 / 50 条）。 */
export interface ItemMasterBoardQuery {
  pageIndex?: number;
  pageSize?: number;
  keyword?: string;
  onlyUncategorized?: boolean;
  onlyMissingVisual?: boolean;
}

/**
 * GET /api/Basics/ItemMaster/Board —— 当页料号 + 分类选项 + 可绑定模板 + 分页信息。
 *
 * 2026-12-09 改为服务端分页：料号已到数千条，原先把整表塞进一次响应会让页面「无响应」。
 * 关键字与两个筛选条件一并下沉到 SQL，前端不再整表过滤。
 */
export async function getItemMasterBoard(
  query: ItemMasterBoardQuery = {},
): Promise<ItemMasterAdminBoardDto> {
  const params: Record<string, string | number> = {};
  if (query.pageIndex) params.pageIndex = query.pageIndex;
  if (query.pageSize) params.pageSize = query.pageSize;
  if (query.keyword) params.keyword = query.keyword;
  if (query.onlyUncategorized) params.onlyUncategorized = 1;
  if (query.onlyMissingVisual) params.onlyMissingVisual = 1;

  const resp = await http.get<OpsResponse<ItemMasterAdminBoardDto>>('/Basics/ItemMaster/Board', {
    params,
  });
  return unwrap(resp.data, '料号数据读取失败');
}

/** POST /api/Basics/ItemMaster/Save —— 保存基础字段与产品分类（分类必填）。 */
export async function saveItemMaster(dto: ItemMasterSaveDto): Promise<{ id: number; itemCode: string }> {
  const resp = await http.post<OpsResponse<{ id: number; itemCode: string }>>(
    '/Basics/ItemMaster/Save',
    dto,
  );
  return unwrap(resp.data, '料号保存失败');
}

/** POST /api/Basics/ItemMaster/BindPlans —— 保存三张模板槽位（外观必填）。 */
export async function bindItemPlans(bindings: PlanBindingChangeDto[]): Promise<number> {
  const resp = await http.post<OpsResponse<{ changed: number }>>('/Basics/ItemMaster/BindPlans', {
    bindings,
  });
  return unwrap(resp.data, '模板绑定失败')?.changed ?? 0;
}

/** POST /api/Basics/ItemMaster/Toggle —— 启用/停用料号。 */
export async function toggleItemMaster(id: number, enable: boolean): Promise<void> {
  const resp = await http.post<OpsResponse<unknown>>('/Basics/ItemMaster/Toggle', { id, enable });
  unwrap(resp.data, '启停失败');
}
