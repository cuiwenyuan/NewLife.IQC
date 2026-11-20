<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue';
import { getChangeLogOptions, getChangeLogs } from '../api/changeLog';
import type { ChangeLogItemDto, ChangeLogQueryDto } from '../types/api';

/** 对象类型的中文标签；后端返回的是英文标识。 */
const TYPE_TEXT: Record<string, string> = {
  InspectionOrder: '检验单',
  InspectPlan: '检验方案',
  ItemMaster: '物料主数据',
  SupplierContact: '供应商联系人',
};

function daysAgo(n: number): string {
  const d = new Date();
  d.setDate(d.getDate() - n);
  const m = `${d.getMonth() + 1}`.padStart(2, '0');
  const day = `${d.getDate()}`.padStart(2, '0');
  return `${d.getFullYear()}-${m}-${day}`;
}

function nextDay(date: string): string {
  const [y, m, d] = date.split('-').map(Number);
  const t = new Date(y, m - 1, d + 1);
  const mm = `${t.getMonth() + 1}`.padStart(2, '0');
  const dd = `${t.getDate()}`.padStart(2, '0');
  return `${t.getFullYear()}-${mm}-${dd}`;
}

const form = reactive({
  range: [daysAgo(6), daysAgo(0)] as [string, string],
  objectType: '',
  fieldName: '',
  objectID: '',
  operator: '',
});

const objectTypes = ref<string[]>([]);
const fieldMap = ref<Record<string, string[]>>({});
const fieldOptions = computed(() => (form.objectType ? fieldMap.value[form.objectType] ?? [] : []));

const rows = ref<ChangeLogItemDto[]>([]);
const total = ref(0);
const pageIndex = ref(1);
const pageSize = ref(20);
const loading = ref(false);
const query = ref<ChangeLogQueryDto>({});

async function loadOptions() {
  try {
    const opt = await getChangeLogOptions();
    objectTypes.value = opt.objectTypes;
    fieldMap.value = opt.fields;
  } catch {
    objectTypes.value = [];
  }
}

async function load(page = 1) {
  loading.value = true;
  try {
    const merged: ChangeLogQueryDto = {
      ...query.value,
      objectType: form.objectType || null,
      fieldName: form.fieldName || null,
      objectID: form.objectID.trim() || null,
      operator: form.operator.trim() || null,
      dateFrom: form.range?.[0] || null,
      // 后端 dateTo 语义是「不含」，页面按「含截止日」理解 → 顺延一天
      dateTo: form.range?.[1] ? nextDay(form.range[1]) : null,
      pageIndex: page,
      pageSize: pageSize.value,
    };
    const paged = await getChangeLogs(merged);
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

function search() {
  // 换了对象类型，字段下拉要跟着重置，否则会带着别类型的字段去查（必然 0 条）
  if (form.fieldName && !fieldOptions.value.includes(form.fieldName)) form.fieldName = '';
  load(1);
}

function reset() {
  form.range = [daysAgo(6), daysAgo(0)];
  form.objectType = '';
  form.fieldName = '';
  form.objectID = '';
  form.operator = '';
  load(1);
}

function onTypeChange() {
  form.fieldName = '';
  search();
}

function formatTime(value?: string | null): string {
  if (!value) return '—';
  const at = value.indexOf('T');
  return at > 0 ? `${value.slice(0, at)} ${value.slice(at + 1, at + 8)}` : value;
}

function typeText(type: string): string {
  return TYPE_TEXT[type] ?? type;
}

/** 空值在日志里是空串，展示时统一给一个可见的占位，避免「新旧值看起来一样」。 */
function valueText(v?: string | null): string {
  return v == null || v === '' ? '(空)' : v;
}

onMounted(() => {
  loadOptions();
  load(1);
});
</script>

<template>
  <div class="log-page">
    <el-card class="card">
      <template #header>
        <div class="card-head">
          <span class="card-title">变更日志（字段级留痕）</span>
          <span class="head-hint">只记关键动作：检验单提交/审核、方案发布、料号绑定、供应商联系人</span>
        </div>
      </template>

      <el-form :inline="true" @submit.prevent="search">
        <el-form-item label="操作时间">
          <el-date-picker
            v-model="form.range"
            type="daterange"
            value-format="YYYY-MM-DD"
            start-placeholder="起始日"
            end-placeholder="截止日（含）"
            style="width:240px"
          />
        </el-form-item>
        <el-form-item label="对象">
          <el-select v-model="form.objectType" placeholder="全部" clearable style="width:150px" @change="onTypeChange">
            <el-option v-for="t in objectTypes" :key="t" :label="typeText(t)" :value="t" />
          </el-select>
        </el-form-item>
        <el-form-item label="字段">
          <el-select v-model="form.fieldName" placeholder="全部" clearable style="width:170px" :disabled="!form.objectType">
            <el-option label="整对象事件 *" value="*" />
            <el-option v-for="f in fieldOptions" :key="f" :label="f" :value="f" />
          </el-select>
        </el-form-item>
        <el-form-item label="对象ID">
          <el-input v-model="form.objectID" placeholder="精确，如 12 或 M002" clearable style="width:150px" />
        </el-form-item>
        <el-form-item label="操作人">
          <el-input v-model="form.operator" placeholder="模糊" clearable style="width:120px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="loading" @click="search">查询</el-button>
          <el-button @click="reset">重置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card class="card">
      <el-table :data="rows" v-loading="loading" border stripe style="width:100%">
        <el-table-column label="操作时间" width="160">
          <template #default="{ row }">{{ formatTime(row.operateTime) }}</template>
        </el-table-column>
        <el-table-column label="对象" width="130">
          <template #default="{ row }">{{ typeText(row.objectType) }}</template>
        </el-table-column>
        <el-table-column prop="objectID" label="对象ID" width="100" />
        <el-table-column label="字段" width="150">
          <template #default="{ row }">
            <el-tag v-if="row.fieldName === '*'" type="warning" size="small" effect="plain">整对象事件</el-tag>
            <span v-else class="field">{{ row.fieldName }}</span>
          </template>
        </el-table-column>
        <el-table-column label="变更（旧 → 新）" min-width="380">
          <template #default="{ row }">
            <div class="diff">
              <span class="old">{{ valueText(row.oldValue) }}</span>
              <span class="arrow">→</span>
              <span class="new">{{ valueText(row.newValue) }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="操作人" width="120">
          <template #default="{ row }">{{ row.operator || '—' }}</template>
        </el-table-column>
        <el-table-column label="IP" width="130">
          <template #default="{ row }">{{ row.ip || '—' }}</template>
        </el-table-column>
      </el-table>

      <div class="pager">
        <el-pagination
          layout="total, sizes, prev, pager, next, jumper"
          :total="total"
          :page-size="pageSize"
          :current-page="pageIndex"
          :page-sizes="[20, 50, 100, 200]"
          @current-change="(p: number) => load(p)"
          @size-change="(s: number) => { pageSize = s; load(1); }"
        />
      </div>
    </el-card>
  </div>
</template>

<style scoped>
.log-page {
  max-width: 1320px;
  margin: 0 auto;
}
.card {
  margin-bottom: 16px;
}
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}
.card-title {
  font-weight: 600;
  font-size: 15px;
}
.head-hint {
  font-size: 12px;
  color: #909399;
}
.field {
  font-family: Consolas, 'Courier New', monospace;
  font-size: 12px;
}
.diff {
  display: flex;
  align-items: baseline;
  gap: 8px;
  font-size: 13px;
  line-height: 1.5;
}
.old {
  color: #f56c6c;
  text-decoration: line-through;
  word-break: break-all;
}
.arrow {
  color: #c0c4cc;
  flex: none;
}
.new {
  color: #67c23a;
  word-break: break-all;
}
.pager {
  margin-top: 14px;
  display: flex;
  justify-content: flex-end;
}
</style>
