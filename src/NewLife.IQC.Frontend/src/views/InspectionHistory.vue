<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { storeToRefs } from 'pinia';
import { useInspectionStore } from '../stores/inspection';
import type { InspectionOrderQueryDto } from '../types/api';

const store = useInspectionStore();
const router = useRouter();
const {
  orders,
  ordersLoading,
  ordersTotal,
  ordersPageIndex,
  ordersPageSize,
} = storeToRefs(store);

// 本地筛选表单（空值归 null，由 loadOrders 合并进 store.ordersQuery）
const form = ref<InspectionOrderQueryDto>({
  materialCode: '',
  supplierCode: '',
  disposition: '',
  dateFrom: '',
  dateTo: '',
  pageIndex: 1,
  pageSize: 20,
});

function search() {
  store.loadOrders({
    materialCode: form.value.materialCode || null,
    supplierCode: form.value.supplierCode || null,
    disposition: form.value.disposition || null,
    dateFrom: form.value.dateFrom || null,
    dateTo: form.value.dateTo || null,
    pageIndex: 1,
    pageSize: form.value.pageSize,
  });
}

function onPageChange(page: number) {
  store.loadOrders({ pageIndex: page });
}

function onSizeChange(size: number) {
  store.loadOrders({ pageIndex: 1, pageSize: size });
}

function viewReport(row: { id: number }) {
  router.push({ name: 'report', params: { orderId: String(row.id) } });
}

function continueDraft(row: { id: number }) {
  router.push({ path: '/entry', query: { draftId: String(row.id) } });
}

function statusTagType(s: string): '' | 'success' | 'info' | 'warning' | 'danger' {
  switch (s) {
    case 'Completed': return 'success';
    case 'Review': return 'warning';
    case 'Draft': return 'info';
    case 'Voided': return 'danger';
    default: return '';
  }
}

function dispTagType(d: string): '' | 'success' | 'danger' | 'warning' | 'info' {
  switch (d) {
    case 'Accept': return 'success';
    case 'Reject': return 'danger';
    case 'Concession': return 'warning';
    default: return 'info';
  }
}

onMounted(() => store.loadOrders());
</script>

<template>
  <div class="history-page">
    <el-card class="card">
      <template #header><span class="card-title">检验单查询（四维筛选 + 分页）</span></template>
      <el-form :inline="true" @submit.prevent="search">
        <el-form-item label="物料">
          <el-input v-model="form.materialCode" placeholder="物料编码（模糊）" clearable style="width:160px" />
        </el-form-item>
        <el-form-item label="供应商">
          <el-input v-model="form.supplierCode" placeholder="供应商编码（模糊）" clearable style="width:160px" />
        </el-form-item>
        <el-form-item label="处置">
          <el-select v-model="form.disposition" placeholder="全部" clearable style="width:150px">
            <el-option label="接收 Accept" value="Accept" />
            <el-option label="拒收 Reject" value="Reject" />
            <el-option label="让步 Concession" value="Concession" />
            <el-option label="待定 Pending" value="Pending" />
          </el-select>
        </el-form-item>
        <el-form-item label="创建起">
          <el-date-picker v-model="form.dateFrom" type="date" value-format="YYYY-MM-DD" placeholder="起始日" style="width:150px" />
        </el-form-item>
        <el-form-item label="创建止">
          <el-date-picker v-model="form.dateTo" type="date" value-format="YYYY-MM-DD" placeholder="截止日" style="width:150px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="search">查询</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card class="card">
      <el-table :data="orders" v-loading="ordersLoading" border stripe style="width:100%">
        <el-table-column prop="orderNo" label="检验单号" width="170" />
        <el-table-column prop="materialCode" label="物料" width="130" />
        <el-table-column prop="supplierCode" label="供应商" width="120" />
        <el-table-column label="状态" width="110">
          <template #default="{ row }">
            <el-tag :type="statusTagType(row.status)" effect="light">{{ row.status }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="处置" width="120">
          <template #default="{ row }">
            <el-tag :type="dispTagType(row.disposition)" effect="light">{{ row.disposition }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="锁定" width="80" align="center">
          <template #default="{ row }">{{ row.isLocked ? '✓' : '—' }}</template>
        </el-table-column>
        <el-table-column prop="creator" label="创建人" width="110" />
        <el-table-column prop="createTime" label="创建时间" width="180" />
        <el-table-column prop="submitTime" label="提交时间" width="180">
          <template #default="{ row }">{{ row.submitTime ?? '—' }}</template>
        </el-table-column>
        <el-table-column label="操作" fixed="right" min-width="120">
          <template #default="{ row }">
            <el-button text type="primary" @click="viewReport(row)">查看报告</el-button>
          </template>
        </el-table-column>
      </el-table>

      <div class="pager">
        <el-pagination
          layout="total, sizes, prev, pager, next, jumper"
          :total="ordersTotal"
          :page-size="ordersPageSize"
          :current-page="ordersPageIndex"
          :page-sizes="[10, 20, 50, 100]"
          @current-change="onPageChange"
          @size-change="onSizeChange"
        />
      </div>
    </el-card>
  </div>
</template>

<style scoped>
.history-page {
  max-width: 1280px;
  margin: 0 auto;
}
.card {
  margin-bottom: 16px;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.pager {
  margin-top: 14px;
  display: flex;
  justify-content: flex-end;
}
</style>
