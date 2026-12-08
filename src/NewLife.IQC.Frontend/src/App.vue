<script setup lang="ts">
import { useRoute, useRouter } from 'vue-router';
import { computed } from 'vue';
import { useAuthStore } from './stores/auth';

const route = useRoute();
const router = useRouter();
const auth = useAuthStore();
const active = computed(() => route.path);

async function logout(): Promise<void> {
  await auth.logout();
  router.push('/login');
}
</script>

<template>
  <el-container class="app-shell">
    <el-header v-if="route.path !== '/login'" class="app-header">
      <div class="brand">NewLife.IQC · 来料检验追踪</div>
      <el-menu :default-active="active" mode="horizontal" router class="app-menu" :ellipsis="false">
        <template v-if="auth.isSupplier">
          <el-menu-item index="/supplier-report">供应商检验报告</el-menu-item>
        </template>
        <template v-else>
          <el-menu-item index="/workbench">工作台</el-menu-item>
          <el-menu-item index="/entry">检验录入</el-menu-item>
          <el-menu-item index="/history">检验单查询</el-menu-item>
          <!-- 收货单查询：全员只读（登录即可），放一级直达 -->
          <el-menu-item index="/receipts">收货单查询</el-menu-item>
          <el-menu-item index="/statistics">统计看板</el-menu-item>
          <!-- 低频管理工具收纳为下拉（Doc/09 同款收纳思路：作业流一级直达，管理页二级）。
               外层按「canConfigure 或 有录入权限」收敛——料号分类与模板是检验员的活，
               但它是配置性质的页面，按用户要求收进「管理」二级；其余三项各自保留原条件。 -->
          <el-sub-menu v-if="auth.canConfigure || auth.hasPermission('EnterResult')" index="admin-tools">
            <template #title>管理</template>
            <el-menu-item v-if="auth.hasPermission('EnterResult')" index="/item-master">料号分类与模板</el-menu-item>
            <el-menu-item v-if="auth.canConfigure" index="/supplier-contact">供应商联系人</el-menu-item>
            <el-menu-item v-if="auth.canConfigure" index="/change-log">变更日志</el-menu-item>
            <el-menu-item v-if="auth.isAdmin" index="/integration-log">接口调用日志</el-menu-item>
          </el-sub-menu>
        </template>
      </el-menu>
      <div class="user-box">
        <span>{{ auth.user?.displayName || auth.user?.name }}</span>
        <el-button link type="primary" @click="logout">退出</el-button>
      </div>
    </el-header>
    <el-main class="app-main">
      <router-view />
    </el-main>
  </el-container>
</template>

<style>
html,
body,
#app {
  margin: 0;
  height: 100%;
  font-family: -apple-system, 'Microsoft YaHei', 'Segoe UI', sans-serif;
  background: #f5f7fa;
  color: #1f2329;
}
.app-shell {
  min-height: 100vh;
}
.app-header {
  display: flex;
  align-items: center;
  gap: 24px;
  background: #fff;
  border-bottom: 1px solid #e3e6eb;
  padding: 0 20px;
}
.brand {
  font-weight: 600;
  font-size: 16px;
  color: #185fa5;
  white-space: nowrap;
}
.app-menu {
  flex: 1;
  border-bottom: none;
}
.user-box {
  display: flex;
  align-items: center;
  gap: 8px;
  white-space: nowrap;
  font-size: 13px;
  color: #606266;
}
.app-main {
  padding: 18px;
}
</style>
