/**
 * 尺寸规格接口的响应解包（Doc/14 §7）。
 *
 * 自建运维页族是「HTTP 200 + { code, message, data }」：业务失败也不会走 axios 错误分支。
 * 这里钉死三件事——成功取内层 data、业务失败抛异常、补录整批被拒时带上逐行明细；
 * 曾经直接 `return resp.data` 把包装体当业务值，导致分类下拉渲染空、补录失败被当成成功。
 */
import { beforeEach, describe, expect, it, vi } from 'vitest';

vi.mock('../api/http', () => ({
  default: { get: vi.fn(), post: vi.fn() },
}));

import http from '../api/http';
import { getCategories, getMaintenance, quickAddSpecs, SpecQuickError } from '../api/dimensionSpec';

const get = http.get as unknown as ReturnType<typeof vi.fn>;
const post = http.post as unknown as ReturnType<typeof vi.fn>;

beforeEach(() => {
  get.mockReset();
  post.mockReset();
});

describe('getMaintenance', () => {
  it('code=0 时取内层 data（包装体不外泄给调用方）', async () => {
    get.mockResolvedValue({
      data: {
        code: 0,
        message: null,
        data: { itemCode: 'M-1', itemName: '料号', categoryId: 0, dimensionPlanTitle: null, noTemplate: true, rows: [] },
      },
    });

    const result = await getMaintenance('M-1');
    expect(result.itemCode).toBe('M-1');
    expect(result.noTemplate).toBe(true);
    expect(get).toHaveBeenCalledWith('/Basics/DimensionSpecImport/Maintenance', { params: { itemCode: 'M-1' } });
  });

  it('业务失败（code=400 且 HTTP 200）抛异常，带后端文案', async () => {
    get.mockResolvedValue({ data: { code: 400, message: '料号 M-9 不存在，无法解析尺寸规格模板', data: null } });

    await expect(getMaintenance('M-9')).rejects.toThrow('料号 M-9 不存在');
  });
});

describe('getCategories', () => {
  it('下发的是数组本身，不是包装体（否则下拉渲染空）', async () => {
    get.mockResolvedValue({ data: { code: 0, message: null, data: [{ id: 3, name: '阀体', dimensionPlanTitle: null }] } });

    const list = await getCategories();
    expect(Array.isArray(list)).toBe(true);
    expect(list[0]!.name).toBe('阀体');
  });
});

describe('quickAddSpecs', () => {
  it('成功返回结果体', async () => {
    post.mockResolvedValue({
      data: {
        code: 0,
        message: null,
        data: { success: true, message: '补录完成：新建 1 行，更新 0 行', inserted: 1, updated: 0, categoryBound: false, errors: [] },
      },
    });

    const res = await quickAddSpecs({ itemCode: 'M-1', categoryId: 0, rows: [{ inspectItemCode: 'D-LEN', stdValue: 10 }] });
    expect(res.inserted).toBe(1);
    expect(res.message).toContain('新建 1 行');
  });

  it('整批被拒抛 SpecQuickError，明细逐行可取', async () => {
    post.mockResolvedValue({
      data: {
        code: 400,
        message: null,
        data: {
          success: false,
          message: null,
          inserted: 0,
          updated: 0,
          categoryBound: false,
          errors: ['第 1 行（D-LEN）：缺少上偏差或上限（公差换算后都不能为空）'],
        },
      },
    });

    const error = await quickAddSpecs({ itemCode: 'M-1', categoryId: 0, rows: [] }).catch((e) => e as SpecQuickError);
    expect(error).toBeInstanceOf(SpecQuickError);
    expect(error.errors[0]).toContain('缺少上偏差或上限');
    expect(error.message).toContain('缺少上偏差或上限');
  });
});
