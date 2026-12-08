<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { storeToRefs } from 'pinia';
import { ElMessage, ElMessageBox } from 'element-plus';
import { useInspectionStore } from '../stores/inspection';
import { useAuthStore } from '../stores/auth';
import { deleteDraft, exportInspectionLedger, recheckOrder } from '../api/inspectionOrder';
import { exportReportBatch, type ReportExportFormat } from '../api/report';
import RectificationPanel from '../components/RectificationPanel.vue';
import { canRegisterRectification } from '../utils/rectification';
import type { InspectionOrderListItemDto, InspectionOrderQueryDto } from '../types/api';

const store = useInspectionStore();
// 删除 / 整改按业务权限点收敛（权限在 Cube「角色管理」里授予）；后端 [IqcPermission] 才是权威
const auth = useAuthStore();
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
  productionBatchNo: '',
  status: '',
  disposition: '',
  dateFrom: '',
  dateTo: '',
  pageIndex: 1,
  pageSize: 20,
});

/** 与后端 ReportController 的单次上限保持一致，前端先拦一道，避免只收到一条 400 提示。 */
const MAX_BATCH_EXPORT = 50;

/** Element Plus 表格实例：只需要清空勾选这一个方法，不必引入内部类型。 */
const tableRef = ref<{ clearSelection: () => void } | null>(null);
const selectedRows = ref<InspectionOrderListItemDto[]>([]);
const lang = ref<'zh-CN' | 'en-US'>('zh-CN');
const exporting = ref<ReportExportFormat | null>(null);
const exportingLedger = ref(false);

/** 查询与台账导出共用同一套筛选条件，避免「页面筛 A、台账导 B」。分页参数导出时后端忽略。 */
function buildQuery(): InspectionOrderQueryDto {
  return {
    itemCode: form.value.itemCode || null,
    supplierCode: form.value.supplierCode || null,
    productionBatchNo: form.value.productionBatchNo || null,
    status: form.value.status || null,
    disposition: form.value.disposition || null,
    dateFrom: form.value.dateFrom || null,
    dateTo: form.value.dateTo || null,
    pageIndex: 1,
    pageSize: form.value.pageSize,
  };
}

function clearSelection() {
  tableRef.value?.clearSelection();
  selectedRows.value = [];
}

/** 草稿/待检验尚无判定结论，导出空报告没有意义；与单份「查看报告」的展示口径一致。 */
function canSelectForExport(row: InspectionOrderListItemDto): boolean {
  return row.status !== 'Draft' && row.status !== 'Pending';
}

function onSelectionChange(rows: InspectionOrderListItemDto[]) {
  selectedRows.value = rows;
}

/** 批量导出：后端打 ZIP，单号由水印逐份带入；不存在的单号由后端跳过。 */
async function batchExport(format: ReportExportFormat) {
  const ids = selectedRows.value.map((r) => r.id);
  if (!ids.length) {
    ElMessage.warning('请先勾选要导出的检验单');
    return;
  }
  if (ids.length > MAX_BATCH_EXPORT) {
    ElMessage.warning(`单次最多导出 ${MAX_BATCH_EXPORT} 份（已选 ${ids.length} 份），请分批勾选`);
    return;
  }

  exporting.value = format;
  try {
    await exportReportBatch(ids, format, lang.value);
    ElMessage.success(`已导出 ${ids.length} 份报告（ZIP）`);
  } catch {
    // 统一拦截器已提示（400/404/网络错误），这里不重复弹
  } finally {
    exporting.value = null;
  }
}

/** 台账导出：只看当前筛选条件，与勾选无关；后端限 5000 行，超出给出明确提示。 */
async function exportLedger() {
  exportingLedger.value = true;
  try {
    await exportInspectionLedger(buildQuery());
    ElMessage.success('检验台账已导出（xlsx）');
  } catch (e: any) {
    const message = e?.message || '导出台账失败';
    if (e?.status === 404) ElMessage.warning(message);
    else ElMessage.error(message);
  } finally {
    exportingLedger.value = false;
  }
}

function search() {
  // 换筛选条件后旧勾选已不在视野里，留着容易误导出，统一清空；
  // 单纯翻页不清（表格开了 reserve-selection，勾选可跨页累计）。
  clearSelection();
  store.loadOrders(buildQuery());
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

/** 续录：把草稿 Id 带进录入页，由 InspectionEntry 的 ?draftId= 逻辑回填网格。 */
function continueDraft(row: { id: number }) {
  router.push({ path: '/entry', query: { draftId: String(row.id) } });
}

/** 继续检验：待检验/检验中单已预建并占用 RC 行，带 orderId 回填后就地提交原单。 */
function continueInspection(row: { id: number }) {
  router.push({ path: '/entry', query: { orderId: String(row.id) } });
}

/**
 * 复检前置条件与后端一致：只有已锁定（审核完成）且未作废的单才能发起。
 * 未完成 / 检验中的单直接「继续检验」即可，不需要复检。
 */
function canRecheck(row: InspectionOrderListItemDto): boolean {
  return row.isLocked && row.status !== 'Voided';
}

const recheckingId = ref<number | null>(null);

/** 发起复检：后端生成次数 +1 的新单（原单永久保留、不被修改），成功后直接进录入页录新单。 */
async function startRecheck(row: InspectionOrderListItemDto) {
  try {
    await ElMessageBox.confirm(
      `确定对 ${row.orderNo} 发起复检？将生成一张新的检验单（检验次数 +1，原单号指向 ${row.orderNo}），原单数据永久保留且不会被修改。`,
      '发起复检',
      { type: 'warning', confirmButtonText: '生成复检单', cancelButtonText: '取消' },
    );
  } catch {
    return; // 用户取消，无副作用
  }
  recheckingId.value = row.id;
  try {
    const res = await recheckOrder(row.id);
    ElMessage.success(`已生成复检单 ${res.orderNo}（第 ${res.inspectCount} 次检验），即将进入录入页`);
    router.push({ path: '/entry', query: { orderId: String(res.orderId) } });
  } catch (e: any) {
    // 409（原单未完成 / 已作废 / 已有未完成复检单）被全局拦截器静默，这里单独提示
    if (e?.response?.status === 409) {
      ElMessage.warning(e.response.data?.message ?? '当前检验单不满足复检条件');
    }
  } finally {
    recheckingId.value = null;
  }
}

/* ---------------- 整改（C-10） ---------------- */

/**
 * 「整改」按钮只在整批结论为拒收 / 让步接收时出现。
 * 这只是不给错误入口，真判断还在后端；接收的单子点进去也登记不了。
 */
const rectVisible = ref(false);
const rectOrder = ref<{ id: number; orderNo: string; disposition: string; isLocked: boolean }>({
  id: 0,
  orderNo: '',
  disposition: '',
  isLocked: false,
});

function openRectification(row: InspectionOrderListItemDto) {
  rectOrder.value = {
    id: row.id,
    orderNo: row.orderNo,
    disposition: row.disposition,
    isLocked: row.isLocked,
  };
  rectVisible.value = true;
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

// 支持 /history?status=Draft 直达（录入页「去检验单查询」按钮即用此入口），
// 工作台卡片还会带 ?disposition=Reject 之类的预置（本周不合格、待发送报告）。
onMounted(() => {
  const status = route.query.status;
  const disposition = route.query.disposition;
  let preset = false;
  if (typeof status === 'string' && status) {
    form.value.status = status;
    preset = true;
  }
  if (typeof disposition === 'string' && disposition) {
    form.value.disposition = disposition;
    preset = true;
  }
  if (preset) search();
  else store.loadOrders();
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
        <el-form-item label="生产批号">
          <el-input v-model="form.productionBatchNo" placeholder="跨 RC 追溯同一批" clearable style="width:160px" />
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
          <el-button :loading="exportingLedger" @click="exportLedger">导出台账</el-button>
          <span class="hint" style="margin-left:6px">按当前筛选导出 · 最多 5000 行</span>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card class="card">
      <div class="batch-bar">
        <span class="batch-title">批量导出报告</span>
        <el-select v-model="lang" size="small" style="width:106px">
          <el-option label="中文" value="zh-CN" />
          <el-option label="English" value="en-US" />
        </el-select>
        <el-button size="small" :disabled="!selectedRows.length" :loading="exporting === 'xlsx'" @click="batchExport('xlsx')">
          导出 Excel（{{ selectedRows.length }}）
        </el-button>
        <el-button size="small" :disabled="!selectedRows.length" :loading="exporting === 'pdf'" @click="batchExport('pdf')">
          导出 PDF（{{ selectedRows.length }}）
        </el-button>
        <el-button size="small" text :disabled="!selectedRows.length" @click="clearSelection">清空选择</el-button>
        <span class="hint">单次最多 50 份 · 导出件含水印 · 草稿/待检验不可勾选 · 勾选可跨页累计</span>
      </div>

      <el-table
        ref="tableRef"
        :data="orders"
        v-loading="ordersLoading"
        border
        stripe
        row-key="id"
        style="width:100%"
        @selection-change="onSelectionChange"
      >
        <el-table-column type="selection" width="46" reserve-selection :selectable="canSelectForExport" />
        <el-table-column prop="orderNo" label="检验单号" width="170" />
        <el-table-column prop="itemCode" label="物料" width="130" />
        <el-table-column prop="supplierCode" label="供应商" width="120" />
        <el-table-column label="生产批号" width="130">
          <template #default="{ row }">{{ row.productionBatchNo || '—' }}</template>
        </el-table-column>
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
        <el-table-column label="次数" width="76" align="center">
          <template #default="{ row }">
            <el-tag v-if="row.inspectCount > 1" type="warning" effect="plain" size="small">{{ row.inspectCount }}</el-tag>
            <span v-else>{{ row.inspectCount }}</span>
          </template>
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
        <el-table-column label="操作" fixed="right" width="260">
          <template #default="{ row }">
            <!-- 草稿：续录 + 删除；待检验/检验中：继续检验（就地提交原单）；
                 其余：查看报告；已锁定的单再加「发起复检」；拒收/让步的单再加「整改」 -->
            <template v-if="row.status === 'Draft'">
              <el-button text type="primary" @click="continueDraft(row)">继续录入</el-button>
              <el-button v-if="auth.hasPermission('DeleteOrder')" text type="danger" @click="removeDraft(row)">删除</el-button>
            </template>
            <template v-else-if="row.status === 'Pending' || row.status === 'InProgress'">
              <el-button text type="primary" @click="continueInspection(row)">继续检验</el-button>
              <el-button v-if="row.status === 'InProgress'" text type="primary" @click="viewReport(row)">查看报告</el-button>
            </template>
            <template v-else>
              <el-button text type="primary" @click="viewReport(row)">查看报告</el-button>
              <!-- 只有已锁定（审核完成）的单才需要复检；未完成单走上面的「继续检验」 -->
              <el-button
                v-if="canRecheck(row)"
                text
                type="warning"
                :loading="recheckingId === row.id"
                @click="startRecheck(row)"
              >发起复检</el-button>
              <!-- 接收的单子没有整改对象，不摆这个按钮；整改本身也要权限 -->
              <el-button
                v-if="canRegisterRectification(row.disposition) && auth.hasPermission('ManageRectification')"
                text
                type="danger"
                @click="openRectification(row)"
              >整改</el-button>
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

    <!-- 整改抽屉：只在拒收 / 让步的单子上露出入口 -->
    <RectificationPanel
      v-model="rectVisible"
      :order-id="rectOrder.id"
      :order-no="rectOrder.orderNo"
      :disposition="rectOrder.disposition"
      :is-locked="rectOrder.isLocked"
    />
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
.batch-bar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
  margin-bottom: 12px;
}
.batch-title {
  font-weight: 600;
  font-size: 13px;
}
.hint {
  color: #909399;
  font-size: 12px;
}
</style>
