import request from './http';
import type { DefectPhotoDto } from '../types/api';

// 注意：路径不要再写 `/api` 前缀，axios 实例的 baseURL 已经是 `/api`（见 http.ts），
// 否则会拼成 `/api/api/defect-photo` 而 404。
// 另外所有请求都要取 resp.data：axios 返回的是 AxiosResponse 包装对象，不是业务数据本身。

/** POST /api/defect-photo —— 上传一张缺陷照片（multipart/form-data）。 */
export async function uploadDefectPhoto(payload: FormData): Promise<DefectPhotoDto> {
  // 不要手动设 Content-Type：浏览器/axios 需要自动补上 multipart 的 boundary，
  // 手动写死 'multipart/form-data' 会让服务端解析不出表单而报 400/415。
  const resp = await request.post<DefectPhotoDto>('/defect-photo', payload);
  return resp.data;
}

/** GET /api/defect-photo —— 按检验单（可选 + 检验项 + 第几件）查询照片列表。 */
export async function getDefectPhotos(
  orderNo: string,
  itemName?: string,
  pieceNo?: number,
): Promise<DefectPhotoDto[]> {
  const resp = await request.get<DefectPhotoDto[]>('/defect-photo', {
    params: { orderNo, itemName, pieceNo },
  });
  return resp.data;
}
