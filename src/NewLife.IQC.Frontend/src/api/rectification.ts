import http from './http';
import type {
  RectificationDto,
  RectificationListDto,
  RectificationSaveDto,
  RectificationVerifyDto,
} from '../types/api';

/**
 * 整改记录（C-10）接口。
 *
 * 业务规则全在后端 `RectificationService`：只能挂不合格单、快照服务端填、验证必须给批号、闭环后不可改。
 * 前端只负责把规则说清楚（按钮只在 Reject/Concession 时出现），不复制判断。
 */

/** GET /api/rectification?orderId= —— 某张检验单的整改记录（含单据摘要）。 */
export async function getRectifications(orderId: number): Promise<RectificationListDto> {
  const resp = await http.get<RectificationListDto>('/rectification', { params: { orderId } });
  return resp.data;
}

/**
 * GET /api/rectification/pending?rcNumber=&rcLineNo= —— 该 RC 行下未闭环的整改。
 * 复检 / 继续检验时把上一批的整改要求带出来，提醒检验员这次要验证。
 */
export async function getPendingRectifications(rcNumber: string, rcLineNo: number): Promise<RectificationListDto> {
  const resp = await http.get<RectificationListDto>('/rectification/pending', {
    params: { rcNumber, rcLineNo },
    // 只是提示性查询：失败不该在录入页弹红条挡住干活
    suppressErrorMessage: true,
  });
  return resp.data;
}

/** POST /api/rectification —— 登记 / 修改整改（Id=0 新增）。 */
export async function saveRectification(dto: RectificationSaveDto): Promise<RectificationDto> {
  const resp = await http.post<RectificationDto>('/rectification', dto);
  return resp.data;
}

/** POST /api/rectification/{id}/verify —— 登记下批验证结论（Pass 闭环 / Fail 继续跟踪）。 */
export async function verifyRectification(id: number, dto: RectificationVerifyDto): Promise<RectificationDto> {
  const resp = await http.post<RectificationDto>(`/rectification/${id}/verify`, dto);
  return resp.data;
}
