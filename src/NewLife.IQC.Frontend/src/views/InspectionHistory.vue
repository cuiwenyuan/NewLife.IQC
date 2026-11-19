<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { storeToRefs } from 'pinia';
import { ElMessage, ElMessageBox } from 'element-plus';
import { useInspectionStore } from '../stores/inspection';
import { deleteDraft } from '../api/inspectionOrder';
import { pushResults } from '../api/sync';
import type { InspectionOrderQueryDto } from '../types/api';

const store = useInspectionStore();
const router = useRouter();
const route = useRoute();
const {
  orders,
  ordersLoading,
  ordersTotal,
  ordersPageIndex,
  ordersPageSize,
} = storeToRefs(store);

// 本地筛选表单（空值归 null，由 loadOrders 合并进 store.ordersQuery）
const form = ref<InspectionOrderQueryDto>({
  itemCode: '',
  supplierCode: '',
  status: '',
  disposition: '',
  dateFrom: '',
  dateTo: '',
  pageIndex: 1,
  pageSize: 20,
});

function search() {
  store.loadOrders({
    itemCode: form.value.itemCode || null,
    supplierCode: form.value.supplierCode || null,
    status: form.value.status || null,
    disposition: form.value.disposition || null,
    dateFrom: form.value.dateFrom || null,
    dateTo: form.value.dateTo || null,
    pageIndex: 1,
    pageSize: form.value.pageSize,
  });
}

/** 一键只看未完成的续录草稿。 */
function showDraftsOnly() {
  form.value.status = 'Draft';
  search();
}

function onPageChange(page: number) {
  store.loadOrders({ pageIndex: page });
}

function onSizeChange(size: number) {
  store.loadOrders({ pageIndex: 1, pageSize: size });
}

/** 时间列展示：保留到秒，去掉 .NET 序列化带来的毫秒尾巴；空值显示破折号。 */
function formatTime(value?: string | null): string {
  if (!value) return '—';
  const at = value.indexOf('T');
  const text = at > 0 ? `${value.slice(0, at)} ${value.slice(at + 1, at + 9)}` : value;
  return text.endsWith(' 00:00:00') ? text.slice(0, 10) : text;
}

function viewReport(row: { id: number }) {
  router.push({ name: 'report', params: { orderId: String(row.id) } });
}

/** 续录：把草稿 ID 带进录入页，由 InspectionEntry 的 ?draftId= 逻辑回填网格。 */
function continueDraft(row: { id: number }) {
  router.push({ path: '/entry', query: { draftId: String(row.id) } });
}

/** 继续检验：待检验/检验中单已预建并占用 RC 行，带 orderId 回填后就地提交原单。 */
function continueInspection(row: { id: number }) {
  router.push({ path: '/entry', query: { orderId: String(row.id) } });
}

/** 手动回推单张检验结果给 ERP/OA（补推用；定时任务会自动推增量的判定/审核结果）。 */
async function pushOne(row: { orderNo: string }) {
  try {
    const r = await pushResults(row.orderNo);
    if (r.success) ElMessage.success(`${row.orderNo}：${r.message}`);
    else ElMessage.error(r.message || '回推失败');
  } catch (e: any) {
    ElMessage.error(e?.response?.data?.message || e?.message || '回推失败');
  }
}

/** 删除草稿（后端仅允许 Status=Draft，非草稿返回 409）。 */
async function removeDraft(row: { id: number; orderNo: string }) {
  try {
    await ElMessageBox.confirm(
      `确定删除草稿 ${row.orderNo}？该操作不可恢复。`,
      '删除草稿',
      { type: 'warning', confirmButtonText: '删除', cancelButtonText: '取消' },
    );
  } catch {
    return; // 用户取消
  }
  try {
    await deleteDraft(row.id);
    ElMessage.success(`草稿 ${row.orderNo} 已删除`);
    store.loadOrders();
  } catch {
    // 拦截器已提示（409 需单独说明）
  }
}

/** 状态中文名（后端返回英文枚举）。 */
function statusText(s: string): string {
  switch (s) {
    case 'Draft': return '草稿（未完成）';
    case 'Review': return '待审核';
    case 'Completed': return '已完成';
    case 'Voided': return '已作废';
    case 'Pending': return '待检验';
    case 'InProgress': return '检验中';
    default: return s;
  }
}

function statusTagType(s: string): '' | 'success' | 'info' | 'warning' | 'danger' {
  switch (s) {
    case 'Completed': return 'success';
    case 'Review': return 'warning';
    case 'Draft': return 'info';
    case 'Pending': return 'warning';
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

// 支持 /history?status=Draft 直达（录入页「去检验查询」按钮即用此入口）
onMounted(() => {
  const preset = route.query.status;
  if (typeof preset === 'string' && preset) {
    form.value.status = preset;
    search();
  } else {
    store.loadOrders();
  }
});
</script>

<template>
  <div class="history-page">
    <el-card class="card">
      <template #header>
        <span class="card-title">检验单查询（状态 / 四维筛选 + 分页）</span>
      </template>
      <el-form :inline="true" @submit.prevent="search">
        <el-form-item label="状态">
          <el-select v-model="form.status" placeholder="全部" clearable style="width:170px">
            <el-option label="待检验（可继续检验）" value="Pending" />
            <el-option label="检验中" value="InProgress" />
            <el-option label="草稿（未完成，可续录）" value="Draft" />
            <el-option label="待审核" value="Review" />
            <el-option label="已完成" value="Completed" />
            <el-option label="已作废" value="Voided" />
          </el-select>
        </el-form-item>
        <el-form-item label="物料">
          <el-input v-model="form.itemCode" placeholder="物料编码（模糊）" clearable style="width:160px" />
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
          <el-button @click="showDraftsOnly">只看未完成草稿</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card class="card">
      <el-table :data="orders" v-loading="ordersLoading" border stripe style="width:100%">
        <el-table-column prop="orderNo" label="检验单号" width="170" />
        <el-table-column prop="itemCode" label="物料" width="130" />
        <el-table-column prop="supplierCode" label="供应商" width="120" />
        <el-table-column label="状态" width="130">
          <template #default="{ row }">
            <el-tag :type="statusTagType(row.status)" effect="light">{{ statusText(row.status) }}</el-tag>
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
        <el-table-column prop="createUserName" label="创建人" width="110" />
        <el-table-column prop="updateUserName" label="最后更新人" width="110" />
        <el-table-column label="最后更新时间" width="170">
          <template #default="{ row }">{{ formatTime(row.updateTime) }}</template>
        </el-table-column>
        <el-table-column label="创建时间" width="170">
          <template #default="{ row }">{{ formatTime(row.createTime) }}</template>
        </el-table-column>
        <el-table-column label="提交时间" width="170">
          <template #default="{ row }">{{ formatTime(row.submitTime) }}</template>
        </el-table-column>
        <el-table-column label="操作" fixed="right" width="240">
          <template #default="{ row }">
            <!-- 草稿：续录 + 删除；待检验/检验中：继续检验（就地提交原单）；
                 其余：查看报告（草稿/待检验尚无判定结论，报告无意义） -->
            <template v-if="row.status === 'Draft'">
              <el-button text type="primary" @click="continueDraft(row)">继续录入</el-button>
              <el-button text type="danger" @click="removeDraft(row)">删除</el-button>
            </template>
            <template v-else-if="row.status === 'Pending' || row.status === 'InProgress'">
              <el-button text type="primary" @click="continueInspection(row)">继续检验</el-button>
              <el-button v-if="row.status === 'InProgress'" text type="primary" @click="viewReport(row)">查看报告</el-button>
            </template>
            <template v-else>
              <el-button text type="primary" @click="viewReport(row)">查看报告</el-button>
              <el-button
                v-if="row.status === 'Review' || row.status === 'Completed'"
                text
                type="primary"
                @click="pushOne(row)"
              >回推结果</el-button>
            </template>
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
