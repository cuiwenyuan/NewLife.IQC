import { computed, ref } from 'vue';
import { defineStore } from 'pinia';
import { fetchAuthInfo, login as apiLogin, logout as apiLogout, type AuthUserInfo } from '../api/auth';

const TOKEN_KEY = 'iqc_access_token';
const ADMIN_ROLES = ['管理员', '系统管理员', 'admin', 'systemadmin'];
const SUPPLIER_ROLES = ['供应商', 'supplier', 'vendor'];

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string>(localStorage.getItem(TOKEN_KEY) ?? '');
  const user = ref<AuthUserInfo | null>(null);
  const roles = computed<string[]>(() => user.value?.roles ?? []);
  const isAdmin = computed(() => roles.value.some((r) => ADMIN_ROLES.includes(r.toLowerCase())));
  const isSupplier = computed(() => roles.value.some((r) => SUPPLIER_ROLES.includes(r.toLowerCase())));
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
    user.value = await fetchAuthInfo();
  }

  async function logout(): Promise<void> {
    await apiLogout();
    user.value = null;
    setToken('');
  }

  return { token, user, roles, isAdmin, isSupplier, isAuthenticated, login, loadInfo, logout, setToken };
});
