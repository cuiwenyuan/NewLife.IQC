/**
 * 业务权限点的前端判定。
 *
 * 权威永远在后端：前端隐藏按钮只是少给一个错误入口，绕过前端直接调接口照样 403。
 * 抽成纯函数是为了能单测——这里判错不会报错，只会让该出现的人看不到按钮（或反之），最难发现。
 *
 * 判定分两段，与后端 `CurrentUser.HasPermission` 完全对称：
 *   1. `resolved = true`：Cube 授权已就绪（`GET /api/auth/me` 给了权限点集合），严格按集合判断；
 *   2. `resolved = false`：权限资源菜单还没登记，退回角色名映射，避免上线就把所有人锁死。
 */

/** 业务权限点名称，与后端 `IqcPermission` 枚举同名。 */
export type IqcPermissionName =
  | 'CreateOrder'
  | 'EnterResult'
  | 'SubmitOrder'
  | 'DeleteOrder'
  | 'ReviewDisposition'
  | 'ManageRectification'
  | 'ConfigurePlan'
  | 'SystemAdmin'
  | 'ViewReport'
  | 'ViewSupplierReport'
  | 'SendReport';

/** 管理员角色名（小写比较）。与后端 `IqcAccessPolicy.AdminRoles` 一致。 */
export const ADMIN_ROLES = ['管理员', '系统管理员', 'admin', 'systemadmin'];

/**
 * 兼容期的角色名映射，逐条对齐后端 `IqcAccessPolicy.RoleMap`。
 * 两边必须同步：单边改动会出现「按钮能点但接口 403」或「有权限却看不到按钮」。
 */
export const PERMISSION_ROLES: Record<IqcPermissionName, string[]> = {
  CreateOrder: ['主管', '检验员', 'manager', 'inspector'],
  EnterResult: ['主管', '检验员', 'manager', 'inspector'],
  SubmitOrder: ['主管', '检验员', 'manager', 'inspector'],
  DeleteOrder: ['主管', 'manager'],
  ReviewDisposition: ['主管', 'qe', 'manager'],
  ManageRectification: ['主管', 'qe', 'manager'],
  ConfigurePlan: ['qe', '主管', 'manager'],
  SystemAdmin: [],
  ViewReport: ['主管', 'qe', '检验员', 'manager', 'inspector'],
  ViewSupplierReport: ['供应商', 'supplier', 'vendor', '主管', 'qe', '管理员', 'admin'],
  SendReport: ['主管', 'qe', 'manager'],
};

/** 角色名归一化：去空白 + 小写（中文不受影响）。 */
function normalizeRoles(roles: string[] | null | undefined): string[] {
  return (roles ?? []).map((r) => String(r ?? '').trim().toLowerCase()).filter((r) => !!r);
}

/**
 * 按角色名判断权限（兼容期回退路径）。管理员恒为 true，与后端一致。
 */
export function roleHasPermission(
  roles: string[] | null | undefined,
  permission: IqcPermissionName,
): boolean {
  const list = normalizeRoles(roles);
  if (!list.length) return false;
  if (list.some((r) => ADMIN_ROLES.includes(r))) return true;
  const allowed = PERMISSION_ROLES[permission] ?? [];
  return list.some((r) => allowed.includes(r));
}

/**
 * 综合判断：已解析按 Cube 授权，未解析按角色名。
 *
 * @param permission 业务权限点
 * @param options.roles       用户角色名
 * @param options.permissions Cube 授权的权限点集合（未解析时为空）
 * @param options.resolved    是否已由 Cube 解析（对应 `permissionsResolved`）
 */
export function resolvePermission(
  permission: IqcPermissionName,
  options: { roles?: string[] | null; permissions?: Iterable<string> | null; resolved?: boolean },
): boolean {
  if (options?.resolved) {
    // 严格模式：只看 Cube 授权，角色名不再参与判断（否则等于给了一个绕过授权的后门）
    if (!options.permissions) return false;
    for (const item of options.permissions) if (item === permission) return true;
    return false;
  }
  return roleHasPermission(options?.roles, permission);
}
