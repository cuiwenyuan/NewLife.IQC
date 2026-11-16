import request from './http';
import type { DefectPhotoDto } from '../types/api';

/** POST /api/defect-photo —— 上传一张缺陷照片（multipart/form-data）。 */
export function uploadDefectPhoto(payload: FormData): Promise<DefectPhotoDto> {
  return request.post('/api/defect-photo', payload, {
    headers: { 'Content-Type': 'multipart/form-data' },
  });
}

/** GET /api/defect-photo —— 按检验单（可选 + 检验项 + 第几件）查询照片列表。 */
export function getDefectPhotos(
  orderNo: string,
  itemName?: string,
  pieceNo?: number,
): Promise<DefectPhotoDto[]> {
  return request.get('/api/defect-photo', {
    params: { orderNo, itemName, pieceNo },
  });
}
