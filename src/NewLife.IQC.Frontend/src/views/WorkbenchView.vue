<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import { useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { getWorkbenchSummary } from '../api/workbench';
import { getInspectionOrders } from '../api/inspectionOrder';
import { reviewDisposition } from '../api/disposition';
import { useAuthStore } from '../stores/auth';
import type { DispositionKind, InspectionOrderListItemDto, WorkbenchSummaryDto } from '../types/api';

type TabKey = 'Pending' | 'InProgress' | 'Draft' | 'Review';

const router = useRouter();
// 「去审核」按业务权限点收敛：无权审核的人看到队列但不该看到入口（后端 Review 端点同样 403）
const auth = useAuthStore();

// ---- 汇总 ----
const summary = ref<WorkbenchSummaryDto | null>(null);
const summaryLoading = ref(false);

// ---- 标签页列表（复用 GET /api/inspection-order?status=…，不另开接口）----
const activeTab = ref<TabKey>('Pending');
const rows = ref<InspectionOrderListItemDto[]>([]);
const listLoading = ref(false);
const total = ref(0);
const pageIndex = ref(1);
const pageSize = 10;

const TAB_TEXT: Record<TabKey, string> = {
  Pending: '待检',
  InProgress: '检验中',
  Draft: '草稿',
  Review: '待审核',
};

/** 四张可点卡片：点哪张就把下面的列表切到对应状态。 */
const cards = computed(() => {
  const s = summary.value;
  return [
    { key: 'Pending' as TabKey, label: '待检', value: s?.pending ?? 0, hint: '已建单、未开始录入' },
    { key: 'InProgress' as TabKey, label: '检验中', value: s?.inProgress ?? 0, hint: '已开始录入，可继续' },
    { key: 'Draft' as TabKey, label: '草稿', value: s?.draft ?? 0, hint: '中途暂存，可续录' },
    { key: 'Review' as TabKey, label: '待审核', value: s?.review ?? 0, hint: '系统已判定，等处置' },
  ];
});

async function loadSummary() {
  summaryLoading.value = true;
  try {
    summary.value = await getWorkbenchSummary();
  } catch {
    summary.value = null; // 拦截器已提示
  } finally {
    summaryLoading.value = false;
  }
}

async function loadList(page = 1) {
  listLoading.value = true;
  try {
    const paged = await getInspectionOrders({
      status: activeTab.value,
      pageIndex: page,
      pageSize,
    });
    rows.value = paged.items;
    total.value = paged.total;
    pageIndex.value = paged.pageIndex;
  } catch {
    rows.value = [];
    total.value = 0;
  } finally {
    listLoading.value = false;
  }
}

function pickCard(key: TabKey) {
  if (activeTab.value === key) {
    loadList(1);
    return;
  }
  activeTab.value = key;
  loadList(1);
}

function onTabChange() {
  loadList(1);
}

function refresh() {
  loadSummary();
  loadList(pageIndex.value);
}

function onPageChange(page: number) {
  loadList(page);
}

// ---- 行操作 ----
function continueInspection(row: InspectionOrderListItemDto) {
  router.push({ path: '/entry', query: { orderId: String(row.id) } });
}

function continueDraft(row: InspectionOrderListItemDto) {
  router.push({ path: '/entry', query: { draftId: String(row.id) } });
}

function viewReport(row: InspectionOrderListItemDto) {
  router.push({ name: 'report', params: { orderId: String(row.id) } });
}

/** 提示条上的入口：把筛选条件带进查询页（查询页支持 ?status= / ?disposition= 预置）。 */
function openHistory(query: Record<string, string>) {
  router.push({ path: '/history', query });
}

// ---- 审核对话框（Review 行的处置入口；规则与录入页提交后审核一致）----
const reviewDlg = reactive({
  visible: false,
  row: null as InspectionOrderListItemDto | null,
  kind: 'Accept' as DispositionKind,
  approver: '',
  remark: '',
  submitting: false,
});

function openReview(row: InspectionOrderListItemDto) {
  reviewDlg.row = row;
  reviewDlg.kind = 'Accept';
  reviewDlg.approver = '';
  reviewDlg.remark = '';
  reviewDlg.visible = true;
}

async function submitReview() {
  const row = reviewDlg.row;
  if (!row) return;
  // 让步接收必须落批准人（后端同样校验，这里提前拦住，免得白跑一次）
  if (reviewDlg.kind === 'Concession' && !reviewDlg.approver.trim()) {
    ElMessage.warning('让步接收必须填写批准人');
    return;
  }
  reviewDlg.submitting = true;
  try {
    const res = await reviewDisposition(row.id, {
      disposition: reviewDlg.kind,
      approver: reviewDlg.approver.trim() || null,
      remark: reviewDlg.remark.trim() || null,
    });
    ElMessage.success(`处置已锁定：${res.orderNo} → ${res.disposition}`);
    reviewDlg.visible = false;
    // 单子已离开待审核队列，两个数字都要重算
    loadSummary();
    loadList(pageIndex.value);
  } catch (e: any) {
    const status = e?.response?.status;
    if (status === 409 || status === 400) {
      const msg = (e.response?.data as any)?.message ?? '处置被拒绝（已锁定 / 关键项禁止让步）';
      ElMessage.warning(msg);
    }
    // 其余由 http 拦截器统一提示
  } finally {
    reviewDlg.submitting = false;
  }
}

// ---- 展示辅助 ----
function formatTime(value?: string | null): string {
  if (!value) return '—';
  const at = value.indexOf('T');
  const text = at > 0 ? `${value.slice(0, at)} ${value.slice(at + 1, at + 9)}` : value;
  return text.endsWith(' 00:00:00') ? text.slice(0, 10) : text;
}

function statusText(s: string): string {
  switch (s) {
    case 'Pending': return '待检验';
    case 'InProgress': return '检验中';
    case 'Draft': return '草稿';
    case 'Review': return '待审核';
    case 'Completed': return '已完成';
    case 'Voided': return '已作废';
    default: return s;
  }
}

function statusTagType(s: string): '' | 'success' | 'info' | 'warning' | 'danger' {
  switch (s) {
    case 'Review': return 'warning';
    case 'Draft': return 'info';
    case 'Pending': return 'warning';
    case 'Completed': return 'success';
    case 'Voided': return 'danger';
    default: return '';
  }
}

onMounted(() => {
  loadSummary();
  loadList(1);
});
</script>

<template>
  <div class="workbench-page">
    <el-card class="card">
      <template #header>
        <div class="card-head">
          <span class="card-title">工作台（我的待办）</span>
          <span class="head-right">
            <span v-if="summary" class="as-of">数据截至 {{ summary.serverTime }}</span>
            <el-button text type="primary" :loading="summaryLoading || listLoading" @click="refresh">刷新</el-button>
          </span>
        </div>
      </template>

      <div class="cards" v-loading="summaryLoading">
        <div
          v-for="c in cards"
          :key="c.key"
          class="stat-card"
          :class="{ active: activeTab === c.key, zero: c.value === 0 }"
          @click="pickCard(c.key)"
        >
          <div class="stat-label">{{ c.label }}</div>
          <div class="stat-value">{{ c.value }}</div>
          <div class="stat-hint">{{ c.hint }}</div>
        </div>
      </div>

      <div class="tips">
        <el-tag type="danger" effect="plain" class="tip-tag">
          本周不合格 {{ summary?.weekReject ?? 0 }} 批
        </el-tag>
        <span class="tip-text">拒收口径，周一为起点；特采（让步接收）单独统计，不计入拒收。</span>
        <el-button text type="primary" @click="openHistory({ disposition: 'Reject' })">查看不合格批次</el-button>
        <el-divider direction="vertical" />
        <el-tag type="info" effect="plain" class="tip-tag">
          待发送报告 {{ summary?.unsentReport ?? 0 }} 单
        </el-tag>
        <span class="tip-text">已完成但从未发送成功的批次。</span>
        <el-button text type="primary" @click="openHistory({ status: 'Completed' })">查看已完成批次</el-button>
      </div>
    </el-card>

    <el-card class="card">
      <template #header>
        <div class="card-head">
          <span class="card-title">{{ TAB_TEXT[activeTab] }}（{{ total }} 单）</span>
          <el-button
            v-if="activeTab === 'Review'"
            text
            type="primary"
            @click="openHistory({ status: 'Review' })"
          >在查询页查看</el-button>
        </div>
      </template>

      <el-tabs v-model="activeTab" @tab-change="onTabChange">
        <el-tab-pane label="待检" name="Pending" />
        <el-tab-pane label="检验中" name="InProgress" />
        <el-tab-pane label="草稿" name="Draft" />
        <el-tab-pane label="待审核" name="Review" />
      </el-tabs>

      <el-table :data="rows" v-loading="listLoading" border stripe style="width:100%">
        <el-table-column prop="orderNo" label="检验单号" width="170" />
        <el-table-column prop="itemCode" label="物料" width="130" />
        <el-table-column prop="supplierCode" label="供应商" width="120" />
        <el-table-column label="状态" width="110">
          <template #default="{ row }">
            <el-tag :type="statusTagType(row.status)" effect="light">{{ statusText(row.status) }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="createUserName" label="创建人" width="110" />
        <el-table-column label="创建时间" width="170">
          <template #default="{ row }">{{ formatTime(row.createTime) }}</template>
        </el-table-column>
        <el-table-column label="最后更新" width="170">
          <template #default="{ row }">{{ formatTime(row.updateTime) }}</template>
        </el-table-column>
        <el-table-column label="操作" fixed="right" width="230">
          <template #default="{ row }">
            <!-- 待检 / 检验中：就地提交原单；草稿：续录；待审核：处置 → 报告 -->
            <template v-if="row.status === 'Pending' || row.status === 'InProgress'">
              <el-button text type="primary" @click="continueInspection(row)">继续检验</el-button>
            </template>
            <template v-else-if="row.status === 'Draft'">
              <el-button text type="primary" @click="continueDraft(row)">继续录入</el-button>
            </template>
            <template v-else-if="row.status === 'Review'">
              <el-button v-if="auth.hasPermission('ReviewDisposition')" text type="primary" @click="openReview(row)">去审核</el-button>
              <span v-else class="no-perm">无审核权限</span>
            </template>
            <el-button text type="primary" @click="viewReport(row)">报告</el-button>
          </template>
        </el-table-column>
      </el-table>

      <div class="pager">
        <el-pagination
          layout="total, prev, pager, next"
          :total="total"
          :page-size="pageSize"
          :current-page="pageIndex"
          @current-change="onPageChange"
        />
      </div>
    </el-card>

    <el-dialog v-model="reviewDlg.visible" title="处置审核" width="460px">
      <div v-if="reviewDlg.row" class="dlg-order">
        <span class="dlg-no">{{ reviewDlg.row.orderNo }}</span>
        <span class="dlg-meta">{{ reviewDlg.row.itemCode }} · {{ reviewDlg.row.supplierCode || '未指定供应商' }}</span>
      </div>
      <el-form label-width="86px">
        <el-form-item label="处置结论">
          <el-radio-group v-model="reviewDlg.kind">
            <el-radio-button value="Accept">接收</el-radio-button>
            <el-radio-button value="Reject">拒收</el-radio-button>
            <el-radio-button value="Concession">让步接收</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item v-if="reviewDlg.kind === 'Concession'" label="批准人">
          <el-input v-model="reviewDlg.approver" placeholder="让步接收必填" style="width:220px" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="reviewDlg.remark" type="textarea" :rows="2" placeholder="可填处置依据（选填）" />
        </el-form-item>
      </el-form>
      <el-alert
        type="info"
        :closable="false"
        show-icon
        title="审核后处置即锁定；关键项（禁让步）由服务端校验，让步会被拒绝。"
      />
      <template #footer>
        <el-button @click="reviewDlg.visible = false">取消</el-button>
        <el-button type="primary" :loading="reviewDlg.submitting" @click="submitReview">提交处置</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.workbench-page {
  max-width: 1280px;
  margin: 0 auto;
}
.card {
  margin-bottom: 16px;
}
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.head-right {
  display: flex;
  align-items: center;
  gap: 12px;
}
.as-of {
  font-size: 12px;
  color: #909399;
}
.cards {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 12px;
}
.stat-card {
  border: 1px solid #e3e6eb;
  border-radius: 8px;
  padding: 14px 16px;
  cursor: pointer;
  transition: border-color 0.2s, box-shadow 0.2s;
  background: #fff;
}
.stat-card:hover {
  border-color: #b6d3ef;
  box-shadow: 0 2px 8px rgba(24, 95, 165, 0.08);
}
.stat-card.active {
  border-color: #185fa5;
  background: #f2f7fc;
}
.stat-label {
  font-size: 13px;
  color: #606266;
}
.stat-value {
  font-size: 28px;
  font-weight: 600;
  line-height: 1.3;
  color: #185fa5;
}
.stat-card.zero .stat-value {
  color: #a8abb2;
}
.stat-hint {
  font-size: 12px;
  color: #909399;
}
.tips {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 14px;
  padding-top: 12px;
  border-top: 1px dashed #ebeef5;
  font-size: 13px;
  color: #606266;
}
.tip-tag {
  font-weight: 600;
}
.tip-text {
  color: #909399;
  font-size: 12px;
}
.pager {
  margin-top: 14px;
  display: flex;
  justify-content: flex-end;
}
.dlg-order {
  display: flex;
  align-items: baseline;
  gap: 10px;
  margin-bottom: 14px;
}
.dlg-no {
  font-weight: 600;
}
.dlg-meta {
  font-size: 12px;
  color: #909399;
}
/* 无审核权限时占位：说明「为什么这行没有按钮」，避免被当成故障 */
.no-perm {
  font-size: 12px;
  color: #c0c4cc;
}
</style>
