import http from './http';
import type {
  CategoryOptionDto,
  DimensionSpecMaintenanceDto,
  DimensionSpecQuickDto,
  DimensionSpecQuickResultDto,
  MissingSpecDto,
  OpsResponse,
} from '../types/api';

/**
 * 尺寸规格相关接口（Doc/14、Doc/18 P2、Doc/14 §7）。
 *
 * 自建运维页族一律是「HTTP 200 + `{ code, message, data }`」：业务失败也是 200（`code=400`），
 * 所以每个方法都必须判 `code` 再取 `data`。此前这里直接 `return resp.data`，
 * 把包装体当业务值用——「补产品分类」下拉因此渲染成空，补录失败还会被界面当成成功。
 */
function unwrap<T>(resp: OpsResponse<T>, fallback: string): T {
  if (resp && resp.code === 0 && resp.data !== undefined) return resp.data;
  throw new Error(resp?.message || fallback);
}

/** 就地补录被整批拒绝（全有或全无）：带上逐行明细，界面展示首条即可定位。 */
export class SpecQuickError extends Error {
  /** 后端逐行校验错误。 */
  readonly errors: string[];

  constructor(message: string, errors: string[]) {
    super(message);
    this.name = 'SpecQuickError';
    this.errors = errors;
  }
}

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
  const resp = await http.get<OpsResponse<CategoryOptionDto[]>>('/Basics/DimensionSpecImport/Categories');
  return unwrap(resp.data, '产品分类读取失败');
}

/**
 * POST /api/Basics/DimensionSpecImport/Quick —— 就地补录 / 料号页维护规格（Doc/18 P2）。
 *
 * 一次补一个料号的若干行；任一行校验失败后端整批拒绝（`code=400` + `errors` 清单），
 * 这里抛 {@link SpecQuickError} 而不是返回 success=false —— 否则调用方很容易漏判。
 */
export async function quickAddSpecs(dto: DimensionSpecQuickDto): Promise<DimensionSpecQuickResultDto> {
  const resp = await http.post<OpsResponse<DimensionSpecQuickResultDto>>('/Basics/DimensionSpecImport/Quick', dto);
  const body = resp.data;

  if (body && body.code === 0 && body.data) return body.data;

  const errors = body?.data?.errors ?? [];
  throw new SpecQuickError(body?.message || errors[0] || '规格保存失败', errors);
}

/**
 * GET /api/Basics/DimensionSpecImport/Maintenance?itemCode=... —— 料号页「尺寸规格」抽屉清单（Doc/14 §7）。
 *
 * 口径与缺规格预检同源：模板全量适用项 + 已配值 + 模板外历史行。
 * 未配尺寸模板时不报错（noTemplate=true），抽屉只读；权限与写端点 Quick 同档（EnterResult）。
 */
export async function getMaintenance(itemCode: string): Promise<DimensionSpecMaintenanceDto> {
  const resp = await http.get<OpsResponse<DimensionSpecMaintenanceDto>>('/Basics/DimensionSpecImport/Maintenance', {
    params: { itemCode },
  });
  return unwrap(resp.data, '尺寸规格读取失败');
}
