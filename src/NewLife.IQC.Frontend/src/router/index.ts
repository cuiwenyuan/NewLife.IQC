import { createRouter, createWebHashHistory } from 'vue-router';
import InspectionEntry from '../views/InspectionEntry.vue';
import InspectionHistory from '../views/InspectionHistory.vue';
import ReportView from '../views/ReportView.vue';
import LoginView from '../views/LoginView.vue';
import SupplierReportView from '../views/SupplierReportView.vue';
import WorkbenchView from '../views/WorkbenchView.vue';
import StatisticsView from '../views/StatisticsView.vue';
import IntegrationLogView from '../views/IntegrationLogView.vue';
import SupplierContactView from '../views/SupplierContactView.vue';
import ChangeLogView from '../views/ChangeLogView.vue';
import ReceiptQueryView from '../views/ReceiptQueryView.vue';
import ItemMasterAdminView from '../views/ItemMasterAdminView.vue';
import { useAuthStore } from '../stores/auth';
import type { IqcPermissionName } from '../utils/permission';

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
      path: '/history',
      name: 'history',
      component: InspectionHistory,
      meta: { title: '检验单查询' },
    },
    {
      // 收货单查询：内部角色只读（无权限 meta，登录即可读）；供应商账号被下方守卫挡在供应商检验报告页，
      // 因为这里返回全量收货单+检验单状态，超出 Doc/02「供应商仅可见自家 PO Line 报告」的口径。
      // 后端 /api/receipt/query 只挂 EntityAuthorize，权限收敛由前端路由守卫完成。
      path: '/receipts',
      name: 'receipts',
      component: ReceiptQueryView,
      meta: { title: '收货单查询' },
    },
    {
      // 料号分类与模板：检验员日常维护（2026-12-08）。分类 EnterResult、模板同权限；
      // 供应商账号在守卫里已被挡到供应商检验报告，后端 [IqcPermission] 仍是权威。
      path: '/item-master',
      name: 'item-master',
      component: ItemMasterAdminView,
      meta: { title: '料号分类与模板', permission: 'EnterResult' },
    },
    {
      // 路由用英文全拼 /statistics，不用 stats 简写；/stats 保留为重定向，旧书签与文档链接不失效
      path: '/statistics',
      name: 'statistics',
      component: StatisticsView,
      meta: { title: '统计看板' },
    },
    { path: '/stats', redirect: '/statistics' },
    {
      // 供应商联系人属主数据配置，前端按 canConfigure（管理员/主管/QE）收敛，后端 ConfigurePlan 权威校验
      path: '/supplier-contact',
      name: 'supplier-contact',
      component: SupplierContactView,
      meta: { title: '供应商联系人', configureOnly: true },
    },
    {
      // 变更日志是审计视角，按 canConfigure（管理员/主管/QE）收敛；后端 ConfigurePlan 权威校验
      path: '/change-log',
      name: 'change-log',
      component: ChangeLogView,
      meta: { title: '变更日志', configureOnly: true },
    },
    {
      // 接口日志含调用方入参与 IP，仅系统管理员（后端 IqcPermission.SystemAdmin 权威校验）
      path: '/integration-log',
      name: 'integration-log',
      component: IntegrationLogView,
      meta: { title: '接口调用日志', adminOnly: true },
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
      meta: { title: '供应商检验报告' },
    },
  ],
});

// 前端路由守卫：未登录跳登录页；供应商只允许访问供应商检验报告，内部角色禁止进入供应商视图；
// 接口调用日志只有管理员能进（后端仍以 IqcPermission.SystemAdmin 为权威）。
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
  if (!auth.isSupplier && to.path === '/supplier-report') return { path: '/workbench' };
  if (to.meta?.adminOnly && !auth.isAdmin) return { path: '/workbench' };
  if (to.meta?.configureOnly && !auth.canConfigure) return { path: '/workbench' };
  // 业务权限点级的路由（meta.permission）：前端只做「别让人点进去看到空页」，后端仍会 403
  const required = to.meta?.permission as IqcPermissionName | undefined;
  if (required && !auth.hasPermission(required)) return { path: '/workbench' };
  return true;
});

export default router;
