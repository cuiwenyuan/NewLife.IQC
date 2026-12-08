import http from './http';
import type {
  CategoryOptionDto,
  DimensionSpecQuickDto,
  DimensionSpecQuickResultDto,
  MissingSpecDto,
} from '../types/api';

/**
 * GET /api/plan-resolve/missing-specs?itemCode=... —— 缺规格预检（Doc/18 P2）。
 *
 * 用于续录/继续检验场景：预建单的测量项快照在收货时已固化，缺规格项不在其中，
 * 进入录入后按料号拉一次待补清单，提示质检员就地补录。
 */
export async function getMissingSpecs(itemCode: string): Promise<{ itemCode: string; categoryId: number; missing: MissingSpecDto[] }> {
  const resp = await http.get('/plan-resolve/missing-specs', { params: { itemCode } });
  return resp.data;
}

/**
 * GET /api/Basics/DimensionSpecImport/Categories —— 启用中的产品分类清单（补录面板「补产品分类」下拉）。
 *
 * 失败由调用方降级（下拉为空、只能补录不改分类），这里不吞异常，交 store 统一处理。
 */
export async function getCategories(): Promise<CategoryOptionDto[]> {
  const resp = await http.get<CategoryOptionDto[]>('/Basics/DimensionSpecImport/Categories');
  return resp.data;
}

/**
 * POST /api/Basics/DimensionSpecImport/Quick —— 就地补录规格（Doc/18 P2）。
 *
 * 一次补齐一个料号的全部缺项；任一行校验失败后端整批拒绝（400 + errors 清单）。
 */
export async function quickAddSpecs(dto: DimensionSpecQuickDto): Promise<DimensionSpecQuickResultDto> {
  const resp = await http.post<DimensionSpecQuickResultDto>('/Basics/DimensionSpecImport/Quick', dto);
  return resp.data;
}
