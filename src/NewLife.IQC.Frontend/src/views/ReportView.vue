<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { ElMessage } from 'element-plus';
import { getReport } from '../api/report';
import type { InspectionReportDto } from '../types/api';

const route = useRoute();
const orderId = Number(route.params.orderId);
const report = ref<InspectionReportDto | null>(null);
const loading = ref(false);

async function load() {
  if (!orderId) return;
  loading.value = true;
  try {
    report.value = await getReport(orderId);
  } catch (e: any) {
    if (e?.response?.status === 404) ElMessage.error('检验单不存在');
  } finally {
    loading.value = false;
  }
}

function printReport() {
  window.print();
}

function dispLabel(d: string): string {
  return d === 'Accept' ? '接收' : d === 'Reject' ? '拒收' : d === 'Concession' ? '让步接收' : d;
}
function itemResultLabel(r: string): string {
  return r === 'Pass' ? '合格' : r === 'Fail' ? '不合格' : r === 'NA' ? '不适用' : r === 'Pending' ? '待判定' : r;
}

onMounted(load);
</script>

<template>
  <div class="report-page" v-loading="loading">
    <el-card v-if="report" class="card">
      <template #header>
        <span class="card-title">检验报告 · {{ report.orderNo }}</span>
        <el-button text type="primary" @click="printReport">打印</el-button>
      </template>

      <el-descriptions :column="3" border size="small" class="desc">
        <el-descriptions-item label="检验单号">{{ report.orderNo }}</el-descriptions-item>
        <el-descriptions-item label="物料编码">{{ report.materialCode }}</el-descriptions-item>
        <el-descriptions-item label="供应商">{{ report.supplierCode ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="状态">{{ report.status }}</el-descriptions-item>
        <el-descriptions-item label="整批处置">{{ dispLabel(report.disposition) }}</el-descriptions-item>
        <el-descriptions-item label="处置批准人">{{ report.dispositionApprover ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="创建时间">{{ report.createTime }}</el-descriptions-item>
        <el-descriptions-item label="提交时间">{{ report.submitTime ?? '—' }}</el-descriptions-item>
        <el-descriptions-item label="处置日期">{{ report.dispositionDate ?? '—' }}</el-descriptions-item>
      </el-descriptions>

      <div class="summary-line">
        <span>检验项总数：<b>{{ report.itemCount }}</b></span>
        <span>不合格项数：<b :class="{ danger: report.failItemCount > 0 }">{{ report.failItemCount }}</b></span>
        <span class="hint">报告生成时间：{{ report.generatedAt }}</span>
      </div>

      <el-table :data="report.items" border stripe style="width:100%">
        <el-table-column prop="itemName" label="检验项" min-width="160" />
        <el-table-column prop="category" label="类别" width="110" />
        <el-table-column label="单项结论" width="120">
          <template #default="{ row }">
            <el-tag
              :type="row.itemResult === 'Fail' ? 'danger' : row.itemResult === 'Pass' ? 'success' : 'info'"
              effect="light"
            >{{ itemResultLabel(row.itemResult) }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="关键项" width="80" align="center">
          <template #default="{ row }">{{ row.isKeyItem ? '✓' : '—' }}</template>
        </el-table-column>
        <el-table-column label="禁让步" width="80" align="center">
          <template #default="{ row }">{{ row.forbidConcession ? '✓' : '—' }}</template>
        </el-table-column>
        <el-table-column prop="sampleCount" label="抽检件数" width="100" align="center" />
        <el-table-column prop="failCount" label="不合格件数" width="110" align="center">
          <template #default="{ row }"><b :class="{ danger: row.failCount > 0 }">{{ row.failCount }}</b></template>
        </el-table-column>
      </el-table>
    </el-card>
    <el-empty v-else-if="!loading" description="暂无报告数据" />
  </div>
</template>

<style scoped>
.report-page {
  max-width: 1100px;
  margin: 0 auto;
  min-height: 200px;
}
.card {
  margin-bottom: 16px;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.summary-line {
  display: flex;
  gap: 24px;
  align-items: center;
  flex-wrap: wrap;
  margin: 14px 0;
  font-size: 14px;
}
.hint {
  color: #6b7280;
  font-size: 12px;
}
.sent-banner {
  background: #e6f6ef;
  border: 1px solid #b7e3cd;
  color: #1d9e75;
  padding: 8px 12px;
  border-radius: 8px;
  font-size: 12px;
  margin-bottom: 12px;
}
.danger {
  color: #e24b4a;
}
</style>
