<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import { getRectifications, saveRectification, verifyRectification } from '../api/rectification';
import type { RectificationDto, RectificationSaveDto, RectificationVerifyDto } from '../types/api';
import {
  canRegisterRectification,
  isOverdue,
  rectificationStatusLabel,
  rectificationStatusTagType,
  summarizeRectifications,
  verifyResultLabel,
  verifyResultTagType,
} from '../utils/rectification';

/**
 * 整改抽屉（C-10）。
 *
 * 定位是「轻量」：只回答三件事 —— 为什么不合格（原因）、当场怎么处理（临时措施）、
 * 下次到货怎么确认改好了（下批验证）。深度 8D / CAPA 流程不进这里。
 *
 * 校验一律以后端为准：这里的必填与长度只是省一次往返，
 * 真值判断在 `RectificationService`（只能挂不合格单、验证必须给批号、闭环后不可改）。
 */

const props = defineProps<{
  modelValue: boolean;
  orderId: number;
  orderNo?: string;
  disposition?: string | null;
  isLocked?: boolean;
}>();

const emit = defineEmits<{
  (e: 'update:modelValue', v: boolean): void;
  /** 整改数据变更后通知父组件（父组件目前只用于刷新提示，不强制使用）。 */
  (e: 'changed'): void;
}>();

const visible = computed({
  get: () => props.modelValue,
  set: (v: boolean) => emit('update:modelValue', v),
});

const drawerTitle = computed(() =>
  props.orderNo ? `整改记录 · ${props.orderNo}` : '整改记录',
);

const items = ref<RectificationDto[]>([]);
const loading = ref(false);
const summary = computed(() => summarizeRectifications(items.value));
const registerable = computed(() => canRegisterRectification(props.disposition));

async function load() {
  if (!props.orderId) {
    items.value = [];
    return;
  }
  loading.value = true;
  try {
    const res = await getRectifications(props.orderId);
    items.value = res.items ?? [];
  } catch {
    // 统一拦截器已提示；这里清空避免留下上一张单的数据
    items.value = [];
  } finally {
    loading.value = false;
  }
}

// 打开抽屉或换单时才拉数据：关着的时候不该发请求
watch(
  () => [props.modelValue, props.orderId] as const,
  ([open]) => {
    if (open) load();
  },
  { immediate: true },
);

/* ---------------- 登记 / 编辑 ---------------- */

const formVisible = ref(false);
const saving = ref(false);
const editing = ref(false);
const form = ref<RectificationSaveDto>({
  orderId: 0,
  cause: '',
  interimAction: '',
  longTermAction: '',
  owner: '',
  dueDate: '',
});

function openCreate() {
  editing.value = false;
  form.value = { orderId: props.orderId, cause: '', interimAction: '', longTermAction: '', owner: '', dueDate: '' };
  formVisible.value = true;
}

function openEdit(row: RectificationDto) {
  editing.value = true;
  form.value = {
    id: row.id,
    orderId: row.orderId,
    cause: row.cause,
    interimAction: row.interimAction ?? '',
    longTermAction: row.longTermAction ?? '',
    owner: row.owner ?? '',
    dueDate: row.dueDate ? row.dueDate.slice(0, 10) : '',
  };
  formVisible.value = true;
}

async function submitForm() {
  const cause = form.value.cause.trim();
  if (!cause) {
    ElMessage.warning('请填写原因分析');
    return;
  }
  if (cause.length > 500) {
    ElMessage.warning('原因分析最多 500 个字符');
    return;
  }
  saving.value = true;
  try {
    await saveRectification({
      ...form.value,
      cause,
      orderId: props.orderId,
      interimAction: form.value.interimAction?.trim() || null,
      longTermAction: form.value.longTermAction?.trim() || null,
      owner: form.value.owner?.trim() || null,
      dueDate: form.value.dueDate || null,
    });
    ElMessage.success(editing.value ? '整改记录已更新' : '整改记录已登记');
    formVisible.value = false;
    await load();
    emit('changed');
  } catch {
    // 400 / 403 由拦截器提示
  } finally {
    saving.value = false;
  }
}

/* ---------------- 下批验证 ---------------- */

const verifyVisible = ref(false);
const verifying = ref(false);
const verifyTarget = ref<RectificationDto | null>(null);
const verifyForm = ref<RectificationVerifyDto>({ verifyBatchNo: '', result: 'Pass', remark: '' });

function openVerify(row: RectificationDto) {
  verifyTarget.value = row;
  // 默认带出上次申报的批号：同一批整改通常连着几批货验证
  verifyForm.value = { verifyBatchNo: row.verifyBatchNo ?? '', result: 'Pass', remark: '' };
  verifyVisible.value = true;
}

async function submitVerify() {
  const target = verifyTarget.value;
  if (!target) return;
  const batchNo = verifyForm.value.verifyBatchNo.trim();
  if (!batchNo) {
    ElMessage.warning('请填写验证批号：说明是哪一批货验证的整改效果');
    return;
  }
  verifying.value = true;
  try {
    await verifyRectification(target.id, {
      verifyBatchNo: batchNo,
      result: verifyForm.value.result,
      remark: verifyForm.value.remark?.trim() || null,
    });
    ElMessage.success(verifyForm.value.result === 'Pass' ? '验证通过，整改已闭环' : '验证不通过，整改继续跟踪');
    verifyVisible.value = false;
    await load();
    emit('changed');
  } catch {
    // 拦截器已提示
  } finally {
    verifying.value = false;
  }
}

/* ---------------- 展示辅助 ---------------- */

function formatDate(value?: string | null): string {
  return value ? value.slice(0, 10) : '—';
}

function formatTime(value?: string | null): string {
  if (!value) return '—';
  const at = value.indexOf('T');
  return at > 0 ? `${value.slice(0, at)} ${value.slice(at + 1, at + 9)}` : value;
}
</script>

<template>
  <el-drawer v-model="visible" :title="drawerTitle" size="62%" destroy-on-close>
    <div class="rect-bar">
      <el-tag :type="disposition === 'Reject' ? 'danger' : disposition === 'Concession' ? 'warning' : 'info'" effect="light">
        整批结论：{{ disposition || '—' }}
      </el-tag>
      <el-tag v-if="isLocked" type="info" effect="plain">单据已锁定</el-tag>
      <span class="hint">
        共 {{ summary.total }} 条 · 整改中 {{ summary.open }} · 已闭环 {{ summary.closed }} · 待验证 {{ summary.pendingVerify }}
      </span>
      <el-button type="primary" size="small" :disabled="!registerable" @click="openCreate">新增整改</el-button>
    </div>

    <el-alert
      v-if="!registerable"
      class="rect-alert"
      type="info"
      :closable="false"
      show-icon
      title="整批结论为接收，没有整改对象"
      description="只有整批结论为拒收（Reject）或让步接收（Concession）的单据才需要登记整改。"
    />

    <el-table :data="items" v-loading="loading" border stripe row-key="id" empty-text="还没有整改记录">
      <el-table-column type="expand">
        <template #default="{ row }">
          <div class="rect-detail">
            <div class="detail-row">
              <span class="detail-label">临时措施</span>
              <span class="detail-value">{{ row.interimAction || '—' }}</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">长期措施</span>
              <span class="detail-value">{{ row.longTermAction || '—' }}</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">验证说明</span>
              <span class="detail-value">{{ row.verifyRemark || '—' }}</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">登记 / 更新</span>
              <span class="detail-value">
                {{ row.createUserName || '—' }} · {{ formatTime(row.createTime) }}
                <template v-if="row.updateUserName"> ｜ {{ row.updateUserName }} · {{ formatTime(row.updateTime) }}</template>
              </span>
            </div>
          </div>
        </template>
      </el-table-column>
      <el-table-column prop="cause" label="原因分析" min-width="200" show-overflow-tooltip />
      <el-table-column label="责任人" width="100">
        <template #default="{ row }">{{ row.owner || '—' }}</template>
      </el-table-column>
      <el-table-column label="要求完成" width="110">
        <template #default="{ row }">
          <span :class="{ overdue: isOverdue(row.dueDate, row.status) }">
            {{ formatDate(row.dueDate) }}<template v-if="isOverdue(row.dueDate, row.status)"> · 逾期</template>
          </span>
        </template>
      </el-table-column>
      <el-table-column label="状态" width="90">
        <template #default="{ row }">
          <el-tag :type="rectificationStatusTagType(row.status)" effect="light" size="small">
            {{ rectificationStatusLabel(row.status) }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column label="验证批号" width="130">
        <template #default="{ row }">{{ row.verifyBatchNo || '—' }}</template>
      </el-table-column>
      <el-table-column label="验证结论" width="110">
        <template #default="{ row }">
          <el-tag :type="verifyResultTagType(row.verifyResult)" effect="plain" size="small">
            {{ verifyResultLabel(row.verifyResult) }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column label="操作" fixed="right" width="150">
        <template #default="{ row }">
          <el-button v-if="row.status !== 'Closed'" text type="primary" @click="openVerify(row)">下批验证</el-button>
          <el-button v-if="row.status !== 'Closed'" text type="primary" @click="openEdit(row)">编辑</el-button>
          <span v-if="row.status === 'Closed'" class="hint">已闭环</span>
        </template>
      </el-table-column>
    </el-table>

    <!-- 登记 / 编辑 -->
    <el-dialog v-model="formVisible" :title="editing ? '编辑整改记录' : '登记整改记录'" width="620px" append-to-body>
      <el-form label-width="92px">
        <el-form-item label="原因分析" required>
          <el-input
            v-model="form.cause"
            type="textarea"
            :rows="3"
            maxlength="500"
            show-word-limit
            placeholder="为什么不合格：供应商来料、工艺、运输还是图纸不一致"
          />
        </el-form-item>
        <el-form-item label="临时措施">
          <el-input
            v-model="form.interimAction"
            type="textarea"
            :rows="2"
            maxlength="500"
            show-word-limit
            placeholder="本批货怎么处理的：全检挑选、返工、退货"
          />
        </el-form-item>
        <el-form-item label="长期措施">
          <el-input
            v-model="form.longTermAction"
            type="textarea"
            :rows="2"
            maxlength="500"
            show-word-limit
            placeholder="供应商后续怎么防止再发：改模具、加检验工位、换材料"
          />
        </el-form-item>
        <el-form-item label="责任人">
          <el-input v-model="form.owner" maxlength="50" show-word-limit placeholder="跟进整改的人（供应商或内部）" />
        </el-form-item>
        <el-form-item label="要求完成">
          <el-date-picker v-model="form.dueDate" type="date" value-format="YYYY-MM-DD" placeholder="整改完成期限" style="width:200px" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="formVisible = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="submitForm">保存</el-button>
      </template>
    </el-dialog>

    <!-- 下批验证 -->
    <el-dialog v-model="verifyVisible" title="下批验证" width="560px" append-to-body>
      <el-alert
        class="rect-alert"
        type="info"
        :closable="false"
        show-icon
        title="验证的是「整改有没有真改好」"
        description="填写验证用的生产批号：一般就是这次判定通过的那批货。验证通过即闭环；不通过则整改继续跟踪。"
      />
      <el-form label-width="92px" style="margin-top:12px">
        <el-form-item label="验证批号" required>
          <el-input v-model="verifyForm.verifyBatchNo" maxlength="50" show-word-limit placeholder="如 L20261201B" />
        </el-form-item>
        <el-form-item label="验证结论">
          <el-radio-group v-model="verifyForm.result">
            <el-radio value="Pass">通过（闭环）</el-radio>
            <el-radio value="Fail">不通过（继续跟踪）</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="验证说明">
          <el-input v-model="verifyForm.remark" type="textarea" :rows="2" maxlength="500" show-word-limit placeholder="本批抽检结果、关键项数据" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="verifyVisible = false">取消</el-button>
        <el-button type="primary" :loading="verifying" @click="submitVerify">提交验证</el-button>
      </template>
    </el-dialog>
  </el-drawer>
</template>

<style scoped>
.rect-bar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
  margin-bottom: 12px;
}
.rect-alert {
  margin-bottom: 12px;
}
.hint {
  color: #909399;
  font-size: 12px;
}
.rect-detail {
  padding: 4px 12px 8px 48px;
  font-size: 13px;
}
.detail-row {
  display: flex;
  gap: 10px;
  padding: 3px 0;
}
.detail-label {
  flex: 0 0 76px;
  color: #909399;
}
.detail-value {
  flex: 1;
  white-space: pre-wrap;
  word-break: break-word;
}
.overdue {
  color: #f56c6c;
  font-weight: 600;
}
</style>
