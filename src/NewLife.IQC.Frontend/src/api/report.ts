import http from './http';
import type { InspectionReportDto, ReportSendRequestDto, ReportSendResultDto } from '../types/api';

/** POST /api/report —— 生成检验报告（按 OrderID 汇总，不持久化）。 */
export async function generateReport(orderId: number): Promise<InspectionReportDto> {
  const resp = await http.post<InspectionReportDto>('/report', { orderID: orderId });
  return resp.data;
}

/** GET /api/report/{orderId} —— 获取检验报告。 */
export async function getReport(orderId: number): Promise<InspectionReportDto> {
  const resp = await http.get<InspectionReportDto>(`/report/${orderId}`);
  return resp.data;
}

/** POST /api/report/send —— 发送检验报告（FR-08），返回回执（不持久化）。 */
export async function sendReport(req: ReportSendRequestDto): Promise<ReportSendResultDto> {
  const resp = await http.post<ReportSendResultDto>('/report/send', req);
  return resp.data;
}
