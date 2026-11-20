import { createRouter, createWebHashHistory } from 'vue-router';
import InspectionEntry from '../views/InspectionEntry.vue';
import ReceiptView from '../views/ReceiptView.vue';
import InspectionHistory from '../views/InspectionHistory.vue';
import ReportView from '../views/ReportView.vue';
import LoginView from '../views/LoginView.vue';
import SupplierReportView from '../views/SupplierReportView.vue';
import WorkbenchView from '../views/WorkbenchView.vue';
import StatisticsView from '../views/StatisticsView.vue';
import { useAuthStore } from '../stores/auth';

const router = createRouter({
  history: createWebHashHistory(),
  routes: [
    // 首页改为工作台（Doc/04 §4.1）：登录即看今日待办，而不是直接进录入页
    { path: '/', redirect: '/workbench' },
    { path: '/login', name: 'login', component: LoginView, meta: { title: '登录' } },
    {
      path: '/workbench',
      name: 'workbench',
      component: WorkbenchView,
      meta: { title: '工作台' },
    },
    {
      path: '/entry',
      name: 'entry',
      component: InspectionEntry,
      meta: { title: '检验录入' },
    },
    {
      path: '/receipt',
      name: 'receipt',
      component: ReceiptView,
      meta: { title: '收货建单' },
    },
    {
      path: '/history',
      name: 'history',
      component: InspectionHistory,
      meta: { title: '检验查询' },
    },
    {
      path: '/stats',
      name: 'stats',
      component: StatisticsView,
      meta: { title: '统计看板' },
    },
    {
      path: '/report/:orderId',
      name: 'report',
      component: ReportView,
      meta: { title: '检验报告' },
    },
    {
      path: '/supplier-report',
      name: 'supplier-report',
      component: SupplierReportView,
      meta: { title: '供应商报告' },
    },
  ],
});

// 前端路由守卫：未登录跳登录页；供应商只允许访问供应商报告，内部角色禁止进入供应商视图。
// 后端仍有 IqcPermissionAttribute 做权威校验，此守卫仅提升体验。
router.beforeEach(async (to) => {
  const auth = useAuthStore();
  if (to.path === '/login') return true;
  if (!auth.isAuthenticated) return { path: '/login' };

  if (!auth.user) {
    try {
      await auth.loadInfo();
    } catch {
      auth.setToken('');
      return { path: '/login' };
    }
  }

  if (auth.isSupplier && to.path !== '/supplier-report') return { path: '/supplier-report' };
  if (!auth.isSupplier && to.path === '/supplier-report') return { path: '/entry' };
  return true;
});

export default router;
