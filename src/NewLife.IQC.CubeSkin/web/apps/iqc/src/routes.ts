import type { RouteRecordRaw } from 'vue-router';

/**
 * IQC 静态路由表：只承载需要显式接管、且不挂菜单的页面。
 *
 * 四个运维页由后端菜单动态注册（见 main.ts 说明），这里刻意留空，
 * 避免与 menuRoutes 注册的同一路径互相抢占，也不得覆盖 /login 等框架路由。
 */
const routes: RouteRecordRaw[] = [];

export default routes;
