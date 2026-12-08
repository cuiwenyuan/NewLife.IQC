<script setup lang="ts">
/**
 * 收货单查询页（全员只读，路由 /receipts）。
 *
 * 需求口径（2026-12-04）：
 *   · 按收货单号 / 供应商编码 / 料号（经收货单行）三条件模糊查询；
 *   · 抬头 + 行明细主子表展示（行放展开区）；
 *   · 行已有检验单时给链接直达（首检 + 历次复检多张全部列出）。
 *
 * 链接目标按用户权限收敛（后端才是权威，这里只做显隐）：
 *   · 未完成单（Draft/Pending/InProgress）→ 录入页 /entry（需 EnterResult）；
 *   · 其余单 → 检验报告 /report/:orderId（需 ViewReport）；
 *   · 无对应权限时降级为纯文本单号，不显示可点链接。
 */
import { onMounted, reactive, ref } from 'vue';
import { useRouter } from 'vue-router';
import { ElMessage } from 'element-plus';
import { queryReceipts } from '../api/receipt';
import { useAuthStore } from '../stores/auth';
import type { ReceiptQueryDto, ReceiptQueryLineDto, ReceiptQueryOrderDto } from '../types/api';

const router = useRouter();
const auth = useAuthStore();

const loading = ref(false);
const list = ref<ReceiptQueryDto[]>([]);
const total = ref(0);

const filters = reactive({
  rcNumber: '',
  supplierCode: '',
  itemCode: '',
});
const paging = reactive({
  pageIndex: 1,
  pageSize: 20,
});

/** 展开行（row-key 是收货单号字符串）：默认展开首页第一张，方便用户一眼看到行明细。 */
const expandedRows = ref<string[]>([]);

async function load() {
  loading.value = true;
  try {
    const result = await queryReceipts({
      rcNumber: filters.rcNumber.trim() || undefined,
      supplierCode: filters.supplierCode.trim() || undefined,
      itemCode: filters.itemCode.trim() || undefined,
      pageIndex: paging.pageIndex,
      pageSize: paging.pageSize,
    });
    list.value = result.items;
    total.value = result.total;
    // 换页/换筛选后展开态清空，只默认展开第一张
    expandedRows.value = result.items.length > 0 ? [result.items[0].rcNumber] : [];
  } catch {
    // 拦截器已提示
  } finally {
    loading.value = false;
  }
}

function onSearch() {
  paging.pageIndex = 1;
  void load();
}

function onReset() {
  filters.rcNumber = '';
  filters.supplierCode = '';
  filters.itemCode = '';
  onSearch();
}

function onPageChange(page: number) {
  paging.pageIndex = page;
  void load();
}

onMounted(load);

/* ---------- 展示辅助 ---------- */

function statusText(s: string): string {
  switch (s) {
    case 'Pending': return '待检验';
    case 'Voided': return '已作废';
    default: return s;
  }
}

function statusTagType(s: string): '' | 'success' | 'info' | 'warning' | 'danger' {
  switch (s) {
    case 'Pending': return 'warning';
    case 'Voided': return 'danger';
    default: return 'info';
  }
}

/** 检验单状态中文名（与检验单查询页同一套口径）。 */
function orderStatusText(s: string): string {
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

function orderStatusTagType(s: string): '' | 'success' | 'info' | 'warning' | 'danger' {
  switch (s) {
    case 'Completed': return 'success';
    case 'Review': return 'warning';
    case 'Draft': return 'info';
    case 'Pending': return 'warning';
    case 'Voided': return 'danger';
    default: return '';
  }
}

/** 未完成单：录入页可打开；已完成流转单：报告页可看。 */
const UNFINISHED = ['Draft', 'Pending', 'InProgress'];

function orderLinkTarget(order: ReceiptQueryOrderDto): string | null {
  if (UNFINISHED.includes(order.status)) {
    if (!auth.hasPermission('EnterResult')) return null;
    // 草稿带 draftId（录入页回填逻辑不同），未开始/进行中带 orderId
    return order.status === 'Draft' ? `/entry?draftId=${order.id}` : `/entry?orderId=${order.id}`;
  }
  return auth.hasPermission('ViewReport') ? `/report/${order.id}` : null;
}

function openOrder(order: ReceiptQueryOrderDto) {
  const target = orderLinkTarget(order);
  if (!target) return;
  void router.push(target);
}

/** 行的检验单提示文案：N 张（首检 + 复检）或「未建检验单」。 */
function orderSummary(line: ReceiptQueryLineDto): string {
  if (line.inspectionOrders.length === 0) return '未建检验单';
  const rechecks = line.inspectionOrders.length - 1;
  return rechecks > 0 ? `${line.inspectionOrders.length} 张（含复检 ${rechecks}）` : '1 张';
}

function fmtDate(d: string | null): string {
  return d ? d.slice(0, 10) : '';
}
</script>

<template>
  <div class="page">
    <h2>收货单查询</h2>
    <p class="page-tip">
      全员只读查询收货单与收货单行；行已有检验单时可直接点开（多张检验单全部列出）。
    </p>

    <!-- 查询条件：收货单号 / 供应商编码 / 料号 -->
    <el-form inline class="search-form" @submit.prevent>
      <el-form-item label="收货单号">
        <el-input
          v-model="filters.rcNumber"
          placeholder="模糊匹配，如 RC-2026"
          clearable
          style="width: 200px"
          @keyup.enter="onSearch"
        />
      </el-form-item>
      <el-form-item label="供应商编码">
        <el-input
          v-model="filters.supplierCode"
          placeholder="模糊匹配"
          clearable
          style="width: 180px"
          @keyup.enter="onSearch"
        />
      </el-form-item>
      <el-form-item label="料号">
        <el-input
          v-model="filters.itemCode"
          placeholder="模糊匹配（按收货单行）"
          clearable
          style="width: 180px"
          @keyup.enter="onSearch"
        />
      </el-form-item>
      <el-form-item>
        <el-button type="primary" :loading="loading" @click="onSearch">查询</el-button>
        <el-button @click="onReset">重置</el-button>
      </el-form-item>
    </el-form>

    <!-- 抬头主表：行明细放展开区 -->
    <el-table
      v-loading="loading"
      :data="list"
      row-key="rcNumber"
      :expand-row-keys="expandedRows"
      border
      stripe
    >
      <el-table-column type="expand">
        <template #default="{ row }">
          <div class="lines-panel">
            <el-table :data="row.lines" border size="small">
              <el-table-column prop="rcLineNo" label="行号" width="60" align="center" />
              <el-table-column prop="itemCode" label="料号" min-width="130">
                <template #default="{ row: line }">
                  {{ line.itemCode }}
                  <div v-if="line.itemName" class="sub-text">{{ line.itemName }}</div>
                </template>
              </el-table-column>
              <el-table-column prop="productionBatchNo" label="生产批号" min-width="110">
                <template #default="{ row: line }">{{ line.productionBatchNo || '—' }}</template>
              </el-table-column>
              <el-table-column prop="poNumber" label="采购订单" min-width="110">
                <template #default="{ row: line }">
                  {{ line.poNumber || '—' }}
                  <span v-if="line.poLineNo" class="sub-text">/ {{ line.poLineNo }}</span>
                </template>
              </el-table-column>
              <el-table-column prop="orderQty" label="订单数量" width="90" align="right" />
              <el-table-column prop="receivedQty" label="实收数量" width="90" align="right" />
              <el-table-column label="关联检验单" min-width="260">
                <template #default="{ row: line }">
                  <template v-if="line.inspectionOrders.length > 0">
                    <div v-for="order in line.inspectionOrders" :key="order.id" class="order-row">
                      <el-link
                        v-if="orderLinkTarget(order)"
                        type="primary"
                        :underline="false"
                        @click="openOrder(order)"
                      >{{ order.orderNo }}</el-link>
                      <span v-else class="order-no-link">{{ order.orderNo }}</span>
                      <el-tag size="small" :type="orderStatusTagType(order.status)" effect="light">
                        {{ orderStatusText(order.status) }}
                      </el-tag>
                      <el-tag
                        v-if="order.inspectCount > 1"
                        size="small"
                        type="warning"
                        effect="plain"
                      >第 {{ order.inspectCount }} 次</el-tag>
                    </div>
                  </template>
                  <span v-else class="sub-text">未建检验单</span>
                </template>
              </el-table-column>
            </el-table>
          </div>
        </template>
      </el-table-column>

      <el-table-column type="index" label="#" width="50" align="center" />
      <el-table-column prop="rcNumber" label="收货单号" min-width="150" />
      <el-table-column prop="poNumber" label="采购订单号" min-width="120">
        <template #default="{ row }">{{ row.poNumber || '—' }}</template>
      </el-table-column>
      <el-table-column label="供应商" min-width="150">
        <template #default="{ row }">
          {{ row.supplierCode || '—' }}
          <div v-if="row.supplierName" class="sub-text">{{ row.supplierName }}</div>
        </template>
      </el-table-column>
      <el-table-column prop="receivedQty" label="实收总数" width="90" align="right" />
      <el-table-column label="收货日期" width="110" align="center">
        <template #default="{ row }">{{ fmtDate(row.receiptDate) }}</template>
      </el-table-column>
      <el-table-column label="状态" width="90" align="center">
        <template #default="{ row }">
          <el-tag size="small" :type="statusTagType(row.status)" effect="light">
            {{ statusText(row.status) }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column label="行 / 检验单" width="130" align="center">
        <template #default="{ row }">
          {{ row.lines.length }} 行
          <span class="sub-text">
            / {{ row.lines.reduce((n: number, l: ReceiptQueryLineDto) => n + l.inspectionOrders.length, 0) }} 单
          </span>
        </template>
      </el-table-column>
      <el-table-column prop="source" label="来源" width="80" align="center">
        <template #default="{ row }">{{ row.source || '—' }}</template>
      </el-table-column>
    </el-table>

    <el-empty v-if="!loading && list.length === 0" description="没有符合条件的收货单" />

    <el-pagination
      v-model:current-page="paging.pageIndex"
      :page-size="paging.pageSize"
      :total="total"
      layout="total, prev, pager, next"
      class="pager"
      @current-change="onPageChange"
    />
  </div>
</template>

<style scoped>
.page {
  padding: 16px 24px;
}
.page-tip {
  color: var(--el-text-color-secondary);
  font-size: 13px;
  margin: 4px 0 12px;
}
.search-form {
  margin-bottom: 8px;
}
.lines-panel {
  padding: 8px 16px 8px 48px;
}
.sub-text {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.order-row {
  display: flex;
  align-items: center;
  gap: 8px;
  line-height: 24px;
}
.order-no-link {
  color: var(--el-text-color-primary);
}
.pager {
  margin-top: 12px;
  justify-content: flex-end;
}
</style>
