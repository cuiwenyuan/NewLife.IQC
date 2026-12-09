import http from './http';
import type {
  SupplierContactBoardDto,
  SupplierContactDeleteResultDto,
  SupplierContactSaveDto,
  SupplierContactSaveResultDto,
} from '../types/api';

/** GET /api/supplier-contact —— 看板：供应商列表（服务端分页）+ 指定供应商的联系人。 */
export async function getSupplierContacts(
  supplierCode?: string | null,
  keyword?: string | null,
  pageIndex = 1,
  pageSize = 50,
): Promise<SupplierContactBoardDto> {
  const resp = await http.get<SupplierContactBoardDto>('/supplier-contact', {
    params: { supplierCode: supplierCode || null, keyword: keyword || null, pageIndex, pageSize },
  });
  return resp.data;
}

/** POST /api/supplier-contact —— 新增或更新联系人（id=0 新增；主联系人自动互斥）。 */
export async function saveSupplierContact(
  dto: SupplierContactSaveDto,
): Promise<SupplierContactSaveResultDto> {
  const resp = await http.post<SupplierContactSaveResultDto>('/supplier-contact', dto);
  return resp.data;
}

/** DELETE /api/supplier-contact/{id} —— 删除联系人（删主联系人会自动移交给其它可用联系人）。 */
export async function deleteSupplierContact(id: number): Promise<SupplierContactDeleteResultDto> {
  const resp = await http.delete<SupplierContactDeleteResultDto>(`/supplier-contact/${id}`);
  return resp.data;
}
