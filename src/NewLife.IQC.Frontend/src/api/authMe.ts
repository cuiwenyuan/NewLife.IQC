import http from './http';
import type { IqcPermissionName } from '../utils/permission';

/**
 * 当前登录用户与业务权限（`GET /api/auth/me`）。
 *
 * 权限点在 Cube 后台「角色管理」里授予，后端把它解析成一张清单下发；
 * 前端只用它决定按钮显隐，不做任何服务端判断的替代。
 */
export interface AuthMeDto {
  id: number;
  name: string;
  displayName?: string | null;
  roles: string[];
  permissions: IqcPermissionName[];
  /** 是否已由 Cube 授权体系解析。false 表示后端正在回退角色名映射（首次部署尚未授权时会出现）。 */
  permissionsResolved: boolean;
  isSupplier: boolean;
  supplierCode?: string | null;
}

/** 取当前用户与业务权限点。未登录时后端返回 401，由 http 拦截器统一处理。 */
export function getAuthMe(): Promise<AuthMeDto> {
  return http.get<AuthMeDto>('/auth/me').then((r) => r.data);
}
