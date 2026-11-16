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

/**
 * POST /api/report/send —— 发送前预检（confirmed=false）：只解析收件人并回预览，不投递、不写日志。
 */
export async function previewReportSend(
  orderId: number,
  channel = 'Screen',
  lang = 'zh-CN',
): Promise<ReportSendResultDto> {
  const resp = await http.post<ReportSendResultDto>('/report/send', {
    orderID: orderId,
    channel,
    confirmed: false,
    language: lang,
  });
  return resp.data;
}

/** POST /api/report/send —— 二次确认后发送（confirmed 必须为 true），后端落 SendLog。 */
export async function sendReport(req: ReportSendRequestDto): Promise<ReportSendResultDto> {
  const resp = await http.post<ReportSendResultDto>('/report/send', req);
  return resp.data;
}

/** 导出格式。 */
export type ReportExportFormat = 'xlsx' | 'pdf';

/** 从 Content-Disposition 解析文件名，缺失时退回默认名。 */
function resolveFileName(disposition: string | undefined, fallback: string): string {
  if (!disposition) return fallback;
  // 兼容 filename*=UTF-8''xxx 与 filename="xxx" 两种写法
  const star = /filename\*=UTF-8''([^;]+)/i.exec(disposition);
  if (star?.[1]) return decodeURIComponent(star[1].replace(/"/g, ''));
  const plain = /filename="?([^";]+)"?/i.exec(disposition);
  return plain?.[1] ? decodeURIComponent(plain[1]) : fallback;
}

/** 触发浏览器下载（生成一次性 object URL，下载后立即释放）。 */
function download(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

/** GET /api/report/{orderId}/export —— 导出单份报告（Excel / PDF），浏览器直接下载。 */
export async function exportReport(orderId: number, format: ReportExportFormat, lang = 'zh-CN'): Promise<void> {
  const resp = await http.get(`/report/${orderId}/export`, {
    params: { format, lang },
    responseType: 'blob',
  });
  const fileName = resolveFileName(resp.headers['content-disposition'], `report.${format}`);
  download(resp.data as Blob, fileName);
}

/** POST /api/report/export —— 批量导出为 zip（单次上限 50 份，由后端约束）。 */
export async function exportReportBatch(orderIds: number[], format: ReportExportFormat, lang = 'zh-CN'): Promise<void> {
  const resp = await http.post('/report/export', { orderIDs: orderIds, format, language: lang }, { responseType: 'blob' });
  const fileName = resolveFileName(resp.headers['content-disposition'], 'IQC-Reports.zip');
  download(resp.data as Blob, fileName);
}
