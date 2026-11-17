import http from './http';
import type { InspectPlanDto } from '../types/api';

/**
 * GET /api/inspect-plan?material=... —— 获取物料默认已发布方案的适用项（预载默认勾选项）。
 *
 * 后端对「该物料未配置已发布方案」返回 **404**（`InspectPlan.FindDefaultPublished` 为 null），
 * 这是正常业务分支而非异常，因此这里捕获 404 返回 null，由调用方提示「可手动添加检验项」。
 * 其他错误（401/403/500）继续向上抛，走统一拦截器。
 */
export async function getInspectPlan(material: string): Promise<InspectPlanDto | null> {
  try {
    const resp = await http.get<InspectPlanDto>('/inspect-plan', {
      params: { material },
      suppress404Message: true,
    });
    return resp.data;
  } catch (e: any) {
    if (e?.response?.status === 404) return null;
    throw e;
  }
}
