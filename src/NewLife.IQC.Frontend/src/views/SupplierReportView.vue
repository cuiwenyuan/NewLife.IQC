<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { ElMessage } from 'element-plus';
import { getSupplierReport, type SupplierReportDto } from '../api/supplierReport';

const report = ref<SupplierReportDto | null>(null);
const loading = ref(false);

async function load(): Promise<void> {
  loading.value = true;
  try {
    report.value = await getSupplierReport();
  } catch {
    // http 拦截器已经给出错误提示，这里只保持页面稳定。
  } finally {
    loading.value = false;
  }
}

function formatDate(value: string | null): string {
  if (!value) return '-';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString('zh-CN');
}

onMounted(load);
</script>

<template>
  <div>
    <div class="page-head">
      <h2>供应商检验报告</h2>
      <el-button :loading="loading" @click="load">刷新</el-button>
    </div>
    <el-alert
      v-if="report"
      :title="`供应商 ${report.supplierCode} · 共 ${report.poLineCount} 个 PO Line`"
      type="info"
      :closable="false"
      show-icon
    />
    <el-table :data="report?.poLines ?? []" border style="width: 100%; margin-top: 12px" v-loading="loading">
      <el-table-column prop="poNumber" label="PO 号" min-width="140" />
      <el-table-column prop="poLineNo" label="行号" width="90" />
      <el-table-column prop="materialCode" label="物料编码" min-width="140" />
      <el-table-column prop="reportCount" label="报告份数" width="100" align="center" />
      <el-table-column prop="latestDisposition" label="最近结论" width="120" />
      <el-table-column label="最近报告时间" min-width="170">
        <template #default="{ row }">{{ formatDate(row.latestReportDate) }}</template>
      </el-table-column>
      <el-table-column type="expand">
        <template #default="{ row }">
          <el-table :data="row.reports" size="small" border style="width: 70%">
            <el-table-column prop="orderNo" label="报告编号" min-width="150" />
            <el-table-column prop="disposition" label="结论" width="120" />
            <el-table-column label="提交时间" min-width="170">
              <template #default="{ row: item }">{{ formatDate(item.submitTime) }}</template>
            </el-table-column>
          </el-table>
        </template>
      </el-table-column>
    </el-table>
    <el-empty v-if="!loading && report?.poLineCount === 0" description="暂无报告" />
  </div>
</template>

<style scoped>
.page-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 12px;
}
.page-head h2 {
  margin: 0;
  font-size: 18px;
  color: #1f2329;
}
</style>
