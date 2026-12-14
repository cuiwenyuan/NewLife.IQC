<script setup lang="ts">
/**
 * 料号尺寸规格抽屉（Doc/14 §7，2026-12-14）。
 *
 * 解决的问题：以前检验员只能在「缺规格」时补录，已有规格要改（图纸改版、录入抄错）
 * 只能找 QE 走后台 Excel 导入。这里把「随时给任意料号维护尺寸规格」交回给检验员本人。
 *
 * 三条边界写在界面上，不靠口头交代：
 *   1. 只提交改动过的行——`Quick` 是整批全有或全无，提交未填全的行会让整批 400；
 *   2. 上下限由标准值 + 偏差在服务端重算，界面不给手工录上下限，避免两套口径打架；
 *   3. 规格只影响之后新建的检验单——已建单的尺寸快照在 `InspectOrderItem`，判定不回看这里。
 */
import { computed, ref, watch } from 'vue';
import { ElMessage } from 'element-plus';
import { getMaintenance, quickAddSpecs, SpecQuickError } from '../api/dimensionSpec';
import {
  buildBaseline,
  buildQuickPayload,
  dirtySpecRows,
  limitsOf,
  specRowLabel,
  type SpecBaseline,
  type SpecNumericField,
} from '../utils/dimensionSpec';
import type { DimensionSpecMaintenanceDto, DimensionSpecMaintenanceRowDto } from '../types/api';

const props = defineProps<{
  modelValue: boolean;
  itemCode: string;
  /** 是否可改（与写端点同档：后端 Quick 要「录入检验结果」权限）。 */
  canEdit?: boolean;
}>();

const emit = defineEmits<{
  (e: 'update:modelValue', v: boolean): void;
  /** 保存成功：父页面据此刷新（规格变了，尺寸模板列的提示可能跟着变）。 */
  (e: 'changed'): void;
}>();

/** 审计原因：这里改的规格与录入页现场补录不是同一个入口，审计里要分得清。 */
const AUDIT_REASON = '料号页尺寸规格维护';

const visible = computed({
  get: () => props.modelValue,
  set: (v: boolean) => emit('update:modelValue', v),
});

const loading = ref(false);
const saving = ref(false);
const data = ref<DimensionSpecMaintenanceDto | null>(null);
const rows = ref<DimensionSpecMaintenanceRowDto[]>([]);
const baseline = ref<SpecBaseline>({});

const canEdit = computed(() => !!props.canEdit);
/** 未配尺寸模板时不许新增（没有模板就没有「该配什么」），但模板外历史行仍可改值。 */
const canAddRows = computed(() => canEdit.value && !data.value?.noTemplate);

const dirty = computed(() => dirtySpecRows(rows.value, baseline.value));
const pending = computed(() => rows.value.filter((r) => !r.configured).length);
const drawerTitle = computed(() =>
  data.value?.itemName ? `尺寸规格 · ${props.itemCode} ${data.value.itemName}` : `尺寸规格 · ${props.itemCode}`,
);

/** 取数：抽屉打开或换料号时才拉，关着不发请求。 */
async function load(): Promise<void> {
  if (!props.itemCode) return;

  loading.value = true;
  data.value = null;
  rows.value = [];
  baseline.value = {};
  try {
    const res = await getMaintenance(props.itemCode);
    data.value = res;
    // 深拷贝一份：改动直接落在本地副本上，快照留着判断「哪些行改过」
    rows.value = (res.rows ?? []).map((r) => ({ ...r }));
    baseline.value = buildBaseline(rows.value);
  } catch {
    // 统一拦截器已提示；保持空列表，避免显示上一料号的数据
    data.value = null;
  } finally {
    loading.value = false;
  }
}

watch(
  () => [props.modelValue, props.itemCode] as const,
  ([open]) => {
    if (open) load();
  },
  { immediate: true },
);

/** el-input-number 的空值是 undefined，统一收敛成 null（签名比较才不会因 undefined 抖动）。 */
function setNumber(row: DimensionSpecMaintenanceRowDto, field: SpecNumericField, value: number | undefined): void {
  row[field] = value ?? null;
}

function setUnit(row: DimensionSpecMaintenanceRowDto, value: string): void {
  row.unit = value.trim() ? value.trim() : null;
}

function setEquipment(row: DimensionSpecMaintenanceRowDto, value: string): void {
  row.equipment = value.trim() ? value.trim() : null;
}

/** 预览区间文案：标准值/偏差没填全时提示还差什么，而不是显示 0 冒充结果。 */
function rangeText(row: DimensionSpecMaintenanceRowDto): string {
  const limits = limitsOf(row);
  if (!limits) return '—';
  const unit = row.unit ? ` ${row.unit}` : '';
  return `${limits.lower} ~ ${limits.upper}${unit}`;
}

/** 偏差输入精度比标准值多一位：常见「标准值 2 位、偏差 3 位」，多给一位免得被截断。 */
function deviationPrecision(row: DimensionSpecMaintenanceRowDto): number {
  const places = row.decimalPlaces ?? 2;
  return places >= 4 ? 4 : places + 1;
}

async function save(): Promise<void> {
  if (!data.value || !canEdit.value) return;

  const payload = buildQuickPayload(rows.value, baseline.value);
  if (payload.errors.length > 0) {
    ElMessage.warning(payload.errors[0]);
    return;
  }
  if (payload.rows.length === 0) {
    ElMessage.info('没有改动需要保存');
    return;
  }

  saving.value = true;
  try {
    const res = await quickAddSpecs({
      itemCode: data.value.itemCode,
      // 0 = 不改产品分类：维护规格是常事，顺手改归属容易把料号挪错分类
      categoryId: 0,
      reason: AUDIT_REASON,
      rows: payload.rows,
    });
    ElMessage.success(res.message || `已保存 ${payload.rows.length} 行`);
    emit('changed');
    await load();
  } catch (e) {
    // 整批被拒时后端按行给原因（HTTP 200 + code=400），首条就足以定位
    if (e instanceof SpecQuickError) ElMessage.error(e.errors[0] ?? e.message);
    else ElMessage.error(e instanceof Error ? e.message : '保存失败');
  } finally {
    saving.value = false;
  }
}
</script>

<template>
  <el-drawer v-model="visible" :title="drawerTitle" size="66%" destroy-on-close>
    <div v-loading="loading" class="spec-drawer">
      <div class="spec-bar">
        <el-tag v-if="data?.dimensionPlanTitle" type="success" effect="plain" size="small">
          尺寸模板：{{ data.dimensionPlanTitle }}
        </el-tag>
        <el-tag v-else type="warning" effect="plain" size="small">未绑定尺寸模板</el-tag>
        <span class="bar-hint">
          待录入 {{ pending }} 项 · 已改动 {{ dirty.length }} 行
        </span>
        <el-button size="small" :loading="loading" @click="load">刷新</el-button>
      </div>

      <el-alert
        v-if="!canEdit"
        class="spec-alert"
        type="info"
        :closable="false"
        show-icon
        title="只读"
        description="当前账号没有「录入检验结果」权限，尺寸规格由有权限的检验员或 QE 维护。"
      />

      <el-alert
        v-if="data?.noTemplate"
        class="spec-alert"
        type="warning"
        :closable="false"
        show-icon
        title="该料号未绑定尺寸模板，检验时不会检尺寸"
        description="下面只剩模板外的历史规格行（保留但不参与检验）。要启用尺寸检验，请先在「产品分类」或料号上绑定已发布的尺寸模板。"
      />

      <el-alert
        v-else
        class="spec-alert"
        type="info"
        :closable="false"
        show-icon
        title="保存只提交改动过的行"
        description="标准值改动后，上下限由服务端按偏差重新计算；本次修改只对之后新建的检验单生效，已建单的判定不受影响。"
      />

      <el-table :data="rows" border stripe size="small" max-height="calc(100vh - 300px)" empty-text="该料号的尺寸模板没有适用测量项">
        <el-table-column label="测量项" min-width="210">
          <template #default="{ row }">
            <div class="item-cell">
              <span class="item-name">{{ (row as DimensionSpecMaintenanceRowDto).itemName }}</span>
              <span class="item-code">{{ (row as DimensionSpecMaintenanceRowDto).inspectItemCode }}</span>
            </div>
            <div class="item-tags">
              <el-tag v-if="!(row as DimensionSpecMaintenanceRowDto).inTemplate" size="small" type="info" effect="plain">
                模板外·不参与检验
              </el-tag>
              <el-tag v-else-if="!(row as DimensionSpecMaintenanceRowDto).configured" size="small" type="warning" effect="plain">
                待录入
              </el-tag>
              <el-tag
                v-else-if="!(row as DimensionSpecMaintenanceRowDto).enable"
                size="small"
                type="danger"
                effect="plain"
              >
                已停用（保存后恢复）
              </el-tag>
            </div>
          </template>
        </el-table-column>

        <el-table-column label="标准值" width="132">
          <template #default="{ row }">
            <el-input-number
              :model-value="(row as DimensionSpecMaintenanceRowDto).stdValue ?? undefined"
              :controls="false"
              :precision="(row as DimensionSpecMaintenanceRowDto).decimalPlaces ?? 2"
              :disabled="!canEdit"
              size="small"
              placeholder="图纸值"
              style="width: 100%"
              @update:model-value="(v: number | undefined) => setNumber(row as DimensionSpecMaintenanceRowDto, 'stdValue', v)"
            />
          </template>
        </el-table-column>

        <el-table-column label="上偏差 +" width="126">
          <template #default="{ row }">
            <el-input-number
              :model-value="(row as DimensionSpecMaintenanceRowDto).upperDeviation ?? undefined"
              :controls="false"
              :precision="deviationPrecision(row as DimensionSpecMaintenanceRowDto)"
              :disabled="!canEdit"
              size="small"
              placeholder="如 0.1"
              style="width: 100%"
              @update:model-value="(v: number | undefined) => setNumber(row as DimensionSpecMaintenanceRowDto, 'upperDeviation', v)"
            />
          </template>
        </el-table-column>

        <el-table-column label="下偏差 −" width="126">
          <template #default="{ row }">
            <el-input-number
              :model-value="(row as DimensionSpecMaintenanceRowDto).lowerDeviation ?? undefined"
              :controls="false"
              :precision="deviationPrecision(row as DimensionSpecMaintenanceRowDto)"
              :disabled="!canEdit"
              size="small"
              placeholder="如 -0.1"
              style="width: 100%"
              @update:model-value="(v: number | undefined) => setNumber(row as DimensionSpecMaintenanceRowDto, 'lowerDeviation', v)"
            />
          </template>
        </el-table-column>

        <el-table-column label="换算区间" min-width="150">
          <template #default="{ row }">
            <span class="muted">{{ rangeText(row as DimensionSpecMaintenanceRowDto) }}</span>
          </template>
        </el-table-column>

        <el-table-column label="单位" width="88">
          <template #default="{ row }">
            <el-input
              :model-value="(row as DimensionSpecMaintenanceRowDto).unit ?? ''"
              :disabled="!canEdit"
              size="small"
              placeholder="mm"
              @update:model-value="(v: string) => setUnit(row as DimensionSpecMaintenanceRowDto, v)"
            />
          </template>
        </el-table-column>

        <el-table-column label="检具" min-width="140">
          <template #default="{ row }">
            <el-input
              :model-value="(row as DimensionSpecMaintenanceRowDto).equipment ?? ''"
              :disabled="!canEdit"
              size="small"
              placeholder="默认取检验项目字典"
              @update:model-value="(v: string) => setEquipment(row as DimensionSpecMaintenanceRowDto, v)"
            />
          </template>
        </el-table-column>
      </el-table>

      <p v-if="rows.length > 0 && !canAddRows && canEdit" class="spec-tip">
        未绑定尺寸模板时不能新增行：没有模板就没有「该配哪些测量项」的依据。
      </p>
    </div>

    <template #footer>
      <div class="spec-footer">
        <span class="footer-hint">
          {{ dirty.length > 0 ? `将提交 ${dirty.length} 行改动` : '修改数值后即可保存' }}
        </span>
        <el-button size="small" @click="visible = false">关闭</el-button>
        <el-button
          type="primary"
          size="small"
          :loading="saving"
          :disabled="!canEdit || dirty.length === 0"
          @click="save"
        >
          保存改动{{ dirty.length > 0 ? `（${dirty.length}）` : '' }}
        </el-button>
      </div>
    </template>
  </el-drawer>
</template>

<style scoped>
.spec-drawer {
  min-height: 220px;
}
.spec-bar {
  display: flex;
  align-items: center;
  gap: 12px;
  margin-bottom: 10px;
}
.bar-hint {
  margin-left: auto;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.spec-alert {
  margin-bottom: 10px;
}
.item-cell {
  display: flex;
  flex-direction: column;
  line-height: 1.35;
}
.item-name {
  font-weight: 600;
}
.item-code {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.item-tags {
  margin-top: 2px;
}
.item-tags:empty {
  margin-top: 0;
}
.muted {
  color: var(--el-text-color-secondary);
}
.spec-tip {
  margin: 10px 0 0;
  color: var(--el-text-color-secondary);
  font-size: 12px;
  line-height: 1.6;
}
.spec-footer {
  display: flex;
  align-items: center;
  gap: 8px;
}
.footer-hint {
  margin-right: auto;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
</style>
