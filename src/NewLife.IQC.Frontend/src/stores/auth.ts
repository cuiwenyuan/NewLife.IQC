import { computed, ref } from 'vue';
import { defineStore } from 'pinia';
import {
  TOKEN_KEY,
  fetchAuthInfo,
  login as apiLogin,
  logout as apiLogout,
  type AuthUserInfo,
} from '../api/auth';

const USER_KEY = 'iqc_user';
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

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string>(localStorage.getItem(TOKEN_KEY) ?? '');
  const user = ref<AuthUserInfo | null>(readCachedUser());
  const roles = computed<string[]>(() => user.value?.roles ?? []);
  const isAdmin = computed(() => roles.value.some((r) => ADMIN_ROLES.includes(r.toLowerCase())));
  const isSupplier = computed(() => roles.value.some((r) => SUPPLIER_ROLES.includes(r.toLowerCase())));
  /** 是否可做基础数据配置（用于菜单与路由的前端提示；不替代后端权限校验）。 */
  const canConfigure = computed(
    () => isAdmin.value || roles.value.some((r) => CONFIGURE_ROLES.includes(r.trim().toLowerCase().replace(/\s+/g, ''))),
  );
  const isAuthenticated = computed(() => !!token.value);

  function setToken(value: string): void {
    token.value = value;
    if (value) localStorage.setItem(TOKEN_KEY, value);
    else localStorage.removeItem(TOKEN_KEY);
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
    login,
    loadInfo,
    logout,
    clearAuth,
    setToken,
  };
});
