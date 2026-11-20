<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import {
  getIntegrationLogDetail,
  getIntegrationLogs,
  replayIntegrationLog,
} from '../api/integrationLog';
import type { IntegrationLogDetailDto, IntegrationLogItemDto, IntegrationLogQueryDto } from '../types/api';

// ---- 筛选（默认近 7 天：日志表增长快，不设默认窗口等于全表扫）----
function daysAgo(n: number): string {
  const d = new Date();
  d.setDate(d.getDate() - n);
  const m = `${d.getMonth() + 1}`.padStart(2, '0');
  const day = `${d.getDate()}`.padStart(2, '0');
  return `${d.getFullYear()}-${m}-${day}`;
}

const form = reactive({
  range: [daysAgo(6), daysAgo(0)] as [string, string],
  apiName: '',
  appId: '',
  path: '',
  result: '',
  replayOnly: false,
});

const query = ref<IntegrationLogQueryDto>({});
const rows = ref<IntegrationLogItemDto[]>([]);
const total = ref(0);
const pageIndex = ref(1);
const pageSize = ref(20);
const loading = ref(false);

async function load(page = 1) {
  loading.value = true;
  try {
    const merged: IntegrationLogQueryDto = {
      ...query.value,
      dateFrom: form.range?.[0] || null,
      // 后端 dateTo 是「不含」，页面选到日 → 顺延一天，用户按「含当日」理解
      dateTo: form.range?.[1] ? nextDay(form.range[1]) : null,
      apiName: form.apiName.trim() || null,
      appId: form.appId.trim() || null,
      path: form.path.trim() || null,
      result: form.result || null,
      isReplay: form.replayOnly ? true : null,
      pageIndex: page,
      pageSize: pageSize.value,
    };
    const paged = await getIntegrationLogs(merged);
    rows.value = paged.items;
    total.value = paged.total;
    pageIndex.value = paged.pageIndex;
    query.value = merged;
  } catch {
    rows.value = [];
    total.value = 0;
  } finally {
    loading.value = false;
  }
}

function nextDay(date: string): string {
  const [y, m, d] = date.split('-').map(Number);
  const t = new Date(y, m - 1, d + 1);
  const mm = `${t.getMonth() + 1}`.padStart(2, '0');
  const dd = `${t.getDate()}`.padStart(2, '0');
  return `${t.getFullYear()}-${mm}-${dd}`;
}

function search() {
  load(1);
}

function reset() {
  form.range = [daysAgo(6), daysAgo(0)];
  form.apiName = '';
  form.appId = '';
  form.path = '';
  form.result = '';
  form.replayOnly = false;
  load(1);
}

function onPageChange(page: number) {
  load(page);
}

function onSizeChange(size: number) {
  pageSize.value = size;
  load(1);
}

// ---- 详情抽屉 ----
const detailVisible = ref(false);
const detailLoading = ref(false);
const detail = ref<IntegrationLogDetailDto | null>(null);

async function openDetail(row: IntegrationLogItemDto) {
  detailVisible.value = true;
  detailLoading.value = true;
  detail.value = null;
  try {
    detail.value = await getIntegrationLogDetail(row.id);
  } catch {
    // 拦截器已提示
  } finally {
    detailLoading.value = false;
  }
}

// ---- 重放（进程内执行同一段业务代码，不是重发 HTTP）----
const replaying = ref(0);

async function replay(row: IntegrationLogItemDto) {
  try {
    await ElMessageBox.confirm(
      `将按日志 #${row.id} 保存的入参重新执行一次「${row.apiName || row.requestPath}」。\n`
        + '重放会真实写业务数据（收货单按 RC 号、主数据按编码幂等吸收；取消类操作重复执行会返回业务错误）。',
      '确认重放',
      { type: 'warning', confirmButtonText: '重放', cancelButtonText: '取消' },
    );
  } catch {
    return;
  }
  replaying.value = row.id;
  try {
    const res = await replayIntegrationLog(row.id);
    if (res.success) {
      ElMessage.success(`重放成功（新日志 #${res.newLogId}）：${res.message}`);
    } else {
      ElMessage.warning(`重放未成功（新日志 #${res.newLogId}，状态码 ${res.statusCode}）：${res.message}`);
    }
    load(pageIndex.value);
    if (detailVisible.value) await refreshDetail();
  } catch (e: any) {
    const status = e?.response?.status;
    if (status === 409) {
      const dto = e.response?.data ?? {};
      ElMessage.warning(dto.message || '该条日志没有保存完整入参，无法重放');
    }
    // 其余由 http 拦截器统一提示（403 需管理员权限）
  } finally {
    replaying.value = 0;
  }
}

async function refreshDetail() {
  if (!detail.value) return;
  try {
    detail.value = await getIntegrationLogDetail(detail.value.log.id);
  } catch {
    /* 忽略：详情刷新失败不影响列表 */
  }
}

// ---- 展示辅助 ----
function formatTime(value?: string | null): string {
  if (!value) return '—';
  const at = value.indexOf('T');
  const text = at > 0 ? `${value.slice(0, at)} ${value.slice(at + 1, at + 8)}` : value;
  return text;
}

function prettyJson(text?: string | null): string {
  if (!text) return '—';
  try {
    return JSON.stringify(JSON.parse(text), null, 2);
  } catch {
    return text; // 非 JSON（异常堆栈、纯文本）原样展示
  }
}

onMounted(() => load(1));
</script>

<template>
  <div class="log-page">
    <el-card class="card">
      <template #header>
        <div class="card-head">
          <span class="card-title">接口调用日志（重放）</span>
          <span class="head-hint">仅系统管理员可见；日志含调用方入参与 IP</span>
        </div>
      </template>

      <el-form :inline="true" @submit.prevent="search">
        <el-form-item label="调用时间">
          <el-date-picker
            v-model="form.range"
            type="daterange"
            value-format="YYYY-MM-DD"
            start-placeholder="起始日"
            end-placeholder="截止日（含）"
            style="width:240px"
          />
        </el-form-item>
        <el-form-item label="接口名">
          <el-input v-model="form.apiName" placeholder="精确，如 Integration.Suppliers" clearable style="width:210px" />
        </el-form-item>
        <el-form-item label="调用方">
          <el-input v-model="form.appId" placeholder="AppId 精确" clearable style="width:140px" />
        </el-form-item>
        <el-form-item label="路径">
          <el-input v-model="form.path" placeholder="模糊匹配" clearable style="width:180px" />
        </el-form-item>
        <el-form-item label="结果">
          <el-select v-model="form.result" placeholder="全部" clearable style="width:110px">
            <el-option label="成功" value="Success" />
            <el-option label="失败" value="Fail" />
          </el-select>
        </el-form-item>
        <el-form-item label="只看重放">
          <el-switch v-model="form.replayOnly" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="loading" @click="search">查询</el-button>
          <el-button @click="reset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card class="card">
      <el-table :data="rows" v-loading="loading" border stripe style="width:100%">
        <el-table-column label="调用时间" width="160">
          <template #default="{ row }">{{ formatTime(row.callTime) }}</template>
        </el-table-column>
        <el-table-column prop="apiName" label="接口" width="200" show-overflow-tooltip />
        <el-table-column label="方法" width="80" align="center">
          <template #default="{ row }">
            <el-tag size="small" effect="plain">{{ row.httpMethod }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="路径" min-width="240" show-overflow-tooltip>
          <template #default="{ row }">{{ row.requestPath }}</template>
        </el-table-column>
        <el-table-column label="调用方" width="160" show-overflow-tooltip>
          <template #default="{ row }">
            <div>{{ row.appId || '—' }}</div>
            <div class="sub">{{ row.callerIp || '—' }}</div>
          </template>
        </el-table-column>
        <el-table-column label="耗时" width="90" align="right">
          <template #default="{ row }">{{ row.elapsedMs }} ms</template>
        </el-table-column>
        <el-table-column label="结果" width="110" align="center">
          <template #default="{ row }">
            <el-tag :type="row.result === 'Success' ? 'success' : 'danger'" effect="light">
              {{ row.result === 'Success' ? '成功' : '失败' }} {{ row.statusCode }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column label="来源" width="110" align="center">
          <template #default="{ row }">
            <el-tag v-if="row.isReplay" type="warning" effect="plain" size="small">重放 #{{ row.sourceLogId }}</el-tag>
            <span v-else class="sub">原始</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" fixed="right" width="140">
          <template #default="{ row }">
            <el-button text type="primary" @click="openDetail(row)">详情</el-button>
            <el-tooltip
              :content="row.canReplay ? '按保存的入参重新执行业务' : '未保存完整入参，无法重放'"
              placement="top"
            >
              <span>
                <el-button
                  text
                  type="warning"
                  :disabled="!row.canReplay"
                  :loading="replaying === row.id"
                  @click="replay(row)"
                >重放</el-button>
              </span>
            </el-tooltip>
          </template>
        </el-table-column>
      </el-table>

      <div class="pager">
        <el-pagination
          layout="total, sizes, prev, pager, next, jumper"
          :total="total"
          :page-size="pageSize"
          :current-page="pageIndex"
          :page-sizes="[20, 50, 100, 200]"
          @current-change="onPageChange"
          @size-change="onSizeChange"
        />
      </div>
    </el-card>

    <el-drawer v-model="detailVisible" title="接口日志详情" size="720px">
      <div v-loading="detailLoading">
        <template v-if="detail">
          <el-descriptions :column="2" border size="small">
            <el-descriptions-item label="日志编号">{{ detail.log.id }}</el-descriptions-item>
            <el-descriptions-item label="调用时间">{{ formatTime(detail.log.callTime) }}</el-descriptions-item>
            <el-descriptions-item label="接口名">{{ detail.log.apiName || '—' }}</el-descriptions-item>
            <el-descriptions-item label="耗时">{{ detail.log.elapsedMs }} ms</el-descriptions-item>
            <el-descriptions-item label="方法 / 路径" :span="2">
              {{ detail.log.httpMethod }} {{ detail.log.requestPath }}
            </el-descriptions-item>
            <el-descriptions-item label="调用方">
              {{ detail.log.appId || '—' }} / {{ detail.log.callerIp || '—' }}
            </el-descriptions-item>
            <el-descriptions-item label="结果">
              <el-tag :type="detail.log.result === 'Success' ? 'success' : 'danger'" effect="light">
                {{ detail.log.result }} {{ detail.log.statusCode }}
              </el-tag>
            </el-descriptions-item>
            <el-descriptions-item label="是否重放">
              {{ detail.log.isReplay ? `是（源 #${detail.log.sourceLogId}）` : '否' }}
            </el-descriptions-item>
            <el-descriptions-item label="重放操作人">{{ detail.log.operator || '—' }}</el-descriptions-item>
          </el-descriptions>

          <div class="block-title">入参</div>
          <pre class="code">{{ prettyJson(detail.log.requestBody) }}</pre>

          <div class="block-title">出参 / 异常</div>
          <pre class="code">{{ prettyJson(detail.log.responseBody) }}</pre>

          <div class="block-title">重放链（{{ detail.replays.length }}）</div>
          <el-table :data="detail.replays" border size="small" empty-text="尚未重放过">
            <el-table-column label="新日志" width="90">
              <template #default="{ row }">#{{ row.id }}</template>
            </el-table-column>
            <el-table-column label="时间" width="160">
              <template #default="{ row }">{{ formatTime(row.callTime) }}</template>
            </el-table-column>
            <el-table-column label="结果" width="120">
              <template #default="{ row }">
                <el-tag :type="row.result === 'Success' ? 'success' : 'danger'" effect="light" size="small">
                  {{ row.result }} {{ row.statusCode }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column prop="operator" label="操作人" width="110" />
            <el-table-column prop="responseBody" label="出参摘要" show-overflow-tooltip />
          </el-table>
        </template>
      </div>

      <template #footer>
        <el-button @click="detailVisible = false">关闭</el-button>
        <el-button
          type="warning"
          v-if="detail?.log.canReplay"
          :loading="replaying === detail?.log.id"
          @click="detail && replay(detail.log)"
        >重放这条</el-button>
      </template>
    </el-drawer>
  </div>
</template>

<style scoped>
.log-page {
  max-width: 1440px;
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
.head-hint {
  font-size: 12px;
  color: #909399;
}
.sub {
  font-size: 12px;
  color: #909399;
}
.pager {
  margin-top: 14px;
  display: flex;
  justify-content: flex-end;
}
.block-title {
  margin: 16px 0 6px;
  font-weight: 600;
  font-size: 13px;
  color: #303133;
}
.code {
  margin: 0;
  padding: 10px 12px;
  max-height: 260px;
  overflow: auto;
  background: #f5f7fa;
  border: 1px solid #ebeef5;
  border-radius: 6px;
  font-family: Consolas, 'Courier New', monospace;
  font-size: 12px;
  line-height: 1.5;
  white-space: pre-wrap;
  word-break: break-all;
}
</style>
