import { computed, ref } from 'vue';
import { defineStore } from 'pinia';
import {
  TOKEN_KEY,
  authMode,
  fetchAuthInfo,
  login as apiLogin,
  logout as apiLogout,
  type AuthUserInfo,
} from '../api/auth';
import { getAuthMe } from '../api/authMe';
import { resolvePermission, type IqcPermissionName } from '../utils/permission';

const USER_KEY = 'iqc_user';
/** 与后端 Security/TokenCookieBridgeMiddleware.CookieName 对齐：给浏览器导航打开的后台页还原 Bearer 用。 */
const TOKEN_COOKIE = 'iqc_at';
const ADMIN_ROLES = ['管理员', '系统管理员', 'admin', 'systemadmin'];
const SUPPLIER_ROLES = ['供应商', 'supplier', 'vendor'];
// 主数据配置类页面（方案、料号绑定、供应商联系人）只对管理员 / 主管 / QE 有意义，
// 与后端 IqcPermission.ConfigurePlan 的角色映射保持一致（后端才是权威）。
const CONFIGURE_ROLES = ['管理员', '主管', 'qe', 'admin', 'supervisor', 'manager', 'systemadmin'];

/**
 * 读取缓存的用户信息。
 * JWT 只有 2 小时（OAuthApp 的 TokenExpire=7200），而会话 Cookie 活得比它久，
 * 因此刷新页面时不能只依赖 JWT 取用户信息，否则会无故把已登录用户踢回登录页。
 */
function readCachedUser(): AuthUserInfo | null {
  try {
    const raw = localStorage.getItem(USER_KEY);
    return raw ? (JSON.parse(raw) as AuthUserInfo) : null;
  } catch {
    return null;
  }
}

/**
 * 把令牌同步到 Cookie，供魔方后台运维页使用。
 *
 * 后台页（/Basics/DataPull 等）是服务端渲染、由浏览器导航打开的，带不了 Authorization 头；
 * 后端 TokenCookieBridgeMiddleware 会把这里的 Cookie 还原成 Bearer，页面与页面内 fetch 才认得出人。
 * 仅 WebAPI 模式需要（MVC 模式本来就靠会话 Cookie）。SameSite=Lax：跨站请求不带。
 */
function syncTokenCookie(value: string): void {
  if (authMode !== 'webapi') return;
  // 后台（魔方皮肤）部署在子域时，Cookie 要挂到父域，否则子域的后台运维页读不到。
  const domain = import.meta.env.VITE_COOKIE_DOMAIN;
  const scope = `path=/; SameSite=Lax${domain ? `; Domain=${domain}` : ''}`;
  try {
    document.cookie = value
      ? `${TOKEN_COOKIE}=${encodeURIComponent(value)}; ${scope}`
      : `${TOKEN_COOKIE}=; Max-Age=0; ${scope}`;
  } catch {
    // 隐私模式下 document.cookie 可能被禁用：后台页降级为需手动登录，不影响主流程。
  }
}

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string>(localStorage.getItem(TOKEN_KEY) ?? '');
  // 刷新页面时令牌来自 localStorage，Cookie 可能已被浏览器清理，这里补写一次，
  // 保证「刷新后从菜单点进后台运维页」依然认得出人。
  syncTokenCookie(token.value);
  const user = ref<AuthUserInfo | null>(readCachedUser());
  const roles = computed<string[]>(() => user.value?.roles ?? []);
  const isAdmin = computed(() => roles.value.some((r) => ADMIN_ROLES.includes(r.toLowerCase())));
  const isSupplier = computed(() => roles.value.some((r) => SUPPLIER_ROLES.includes(r.toLowerCase())));
  /** 是否可做基础数据配置（用于菜单与路由的前端提示；不替代后端权限校验）。 */
  const canConfigure = computed(
    () => isAdmin.value || roles.value.some((r) => CONFIGURE_ROLES.includes(r.trim().toLowerCase().replace(/\s+/g, ''))),
  );
  const isAuthenticated = computed(() => !!token.value);

  /** Cube 授予的业务权限点（来自 GET /api/auth/me）。 */
  const permissions = ref<Set<string>>(new Set());
  /** 权限是否已由 Cube 授权体系解析；false 时退回角色名映射（兼容期）。 */
  const permissionsResolved = ref(false);

  /**
   * 是否拥有指定业务权限点。
   * 已由 Cube 解析时严格按授权集合判断，未解析时退回角色名映射——与后端同一套规则。
   * 仅用于按钮显隐，后端 `[IqcPermission]` 才是权威。
   */
  function hasPermission(name: IqcPermissionName): boolean {
    return resolvePermission(name, {
      roles: roles.value,
      permissions: permissions.value,
      resolved: permissionsResolved.value,
    });
  }

  /**
   * 取业务权限点。
   * 失败不抛：权限接口异常时退回角色名判断，不因为读不到权限就让人用不了系统。
   */
  async function loadPermissions(): Promise<void> {
    try {
      const me = await getAuthMe();
      permissions.value = new Set(me.permissions ?? []);
      permissionsResolved.value = !!me.permissionsResolved;
    } catch {
      permissions.value = new Set();
      permissionsResolved.value = false;
    }
  }
  function setToken(value: string): void {
    token.value = value;
    if (value) localStorage.setItem(TOKEN_KEY, value);
    else localStorage.removeItem(TOKEN_KEY);
    syncTokenCookie(value);
  }

  async function login(username: string, password: string): Promise<void> {
    const result = await apiLogin(username, password);
    setToken(result.accessToken);
    await loadInfo();
  }

  async function loadInfo(): Promise<void> {
    if (!token.value) return;
    try {
      const info = await fetchAuthInfo();
      user.value = info;
      localStorage.setItem(USER_KEY, JSON.stringify(info));
      // 权限点单独取一次：/Sso/UserInfo 与 /Auth/Info 只给角色，不给业务权限点
      await loadPermissions();
    } catch (error) {
      // JWT 过期但会话 Cookie 仍有效是正常情况（两者生命周期不同），此时沿用缓存不报错。
      // 若连缓存都没有，说明确实没登录过，向上抛出让调用方处理。
      if (user.value) return;
      throw error;
    }
  }

  /** 只清本地态，不调用服务端登出。会话已失效时（401）用它，避免再发一次必然失败的请求。 */
  function clearAuth(): void {
    user.value = null;
    permissions.value = new Set();
    permissionsResolved.value = false;
    localStorage.removeItem(USER_KEY);
    setToken('');
  }

  async function logout(): Promise<void> {
    await apiLogout();
    clearAuth();
  }

  return {
    token,
    user,
    roles,
    isAdmin,
    isSupplier,
    canConfigure,
    isAuthenticated,
    permissions,
    permissionsResolved,
    hasPermission,
    loadPermissions,
    login,
    loadInfo,
    logout,
    clearAuth,
    setToken,
  };
});
