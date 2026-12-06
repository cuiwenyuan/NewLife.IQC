<!--
  方案绑定（Doc/13、Doc/21）：菜单 Section 覆盖入口。
  一次取整屏 Board，写操作按「发布 / 族默认 / 料号例外 / 换版」拆成四个 JSON 动作。
-->
<template>
  <div class="iqc-page" v-loading="loading">
    <el-alert
      v-if="limitTip"
      type="warning"
      :closable="false"
      show-icon
      class="limit-tip"
      :title="limitTip"
    />

    <el-card shadow="never" class="card">
      <template #header>
        <div class="card-head">
          <span>方案绑定</span>
          <span class="head-right">
            <span class="who">{{ who }}</span>
            <span class="updated">数据截至 {{ formatTime(board?.serverTime) }}</span>
            <el-button size="small" :loading="loading" @click="loadBoard">刷新</el-button>
          </span>
        </div>
      </template>

      <el-tabs v-model="tab">
        <!-- 1. 方案库 -->
        <el-tab-pane label="方案库" name="plans">
          <p class="tip">只有「已发布 + 启用」的方案版本可被料号或族默认引用；发布同编码新版本会自动冻结旧版本。</p>
          <el-table :data="board?.plans || []" size="small" border stripe>
            <el-table-column prop="planCode" label="方案编码" min-width="160" />
            <el-table-column prop="category" label="类别" width="110" :formatter="formatCategory" />
            <el-table-column prop="version" label="版本" width="80" />
            <el-table-column label="状态" width="100">
              <template #default="{ row }">
                <el-tag :type="row.status === 'Published' ? 'success' : 'info'" size="small">
                  {{ row.statusText }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column prop="bindingCount" label="引用数" width="90" />
            <el-table-column prop="publisher" label="发布人" width="120" />
            <el-table-column prop="updateTime" label="更新时间" min-width="170" :formatter="formatTimeColumn" />
            <el-table-column label="操作" width="100" fixed="right">
              <template #default="{ row }">
                <el-button
                  v-if="canWrite"
                  size="small"
                  :disabled="row.status === 'Published' && row.enable"
                  @click="publish(row.id)"
                >
                  发布
                </el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- 2. 族默认 -->
        <el-tab-pane label="族默认模板" name="families">
          <p class="tip">产品族默认外观/功能模板，规格族默认测量模板；料号例外优先级高于族默认。</p>
          <el-form :inline="true" size="small" class="query-form">
            <el-form-item label="族类型">
              <el-select v-model="familyForm.familyType" style="width: 140px" @change="resetFamily">
                <el-option label="产品族" value="Product" />
                <el-option label="规格族" value="Spec" />
              </el-select>
            </el-form-item>
            <el-form-item label="族">
              <el-select v-model="familyForm.familyId" filterable style="width: 220px">
                <el-option
                  v-for="f in families"
                  :key="f.id"
                  :label="`${f.familyCode} ${f.familyName || ''}`"
                  :value="f.id"
                />
              </el-select>
            </el-form-item>
            <el-form-item label="类别">
              <el-select v-model="familyForm.category" style="width: 120px">
                <el-option
                  v-for="c in categoriesForFamily"
                  :key="c.value"
                  :label="c.label"
                  :value="c.value"
                />
              </el-select>
            </el-form-item>
            <el-form-item label="模板">
              <el-select v-model="familyForm.planId" filterable clearable style="width: 240px">
                <el-option label="（未指定）" :value="0" />
                <el-option
                  v-for="p in plansFor(familyForm.category)"
                  :key="p.id"
                  :label="`${p.planCode} v${p.version}（引用 ${p.bindingCount}）`"
                  :value="p.id"
                />
              </el-select>
            </el-form-item>
            <el-form-item v-if="canWrite">
              <el-button type="primary" :disabled="!familyForm.familyId" @click="saveFamilyDefault">
                保存族默认
              </el-button>
            </el-form-item>
          </el-form>

          <el-table :data="families" size="small" border stripe>
            <el-table-column prop="familyCode" label="族编码" min-width="160" />
            <el-table-column prop="familyName" label="族名称" min-width="180" />
            <el-table-column label="当前默认模板" min-width="260">
              <template #default="{ row }">
                <span v-for="c in categoriesFor(row.familyType)" :key="c.value" class="tag">
                  {{ c.label }}：{{ slotLabel(row[c.value as SlotKey]) }}
                </span>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- 3. 料号例外 -->
        <el-tab-pane label="料号例外" name="items">
          <div class="toolbar">
            <div class="left">
              <el-input
                v-model="itemFilter"
                placeholder="筛选料号 / 名称"
                clearable
                size="small"
                style="width: 240px"
              />
              <span class="total">共 {{ filteredItems.length }} 个料号，待保存 {{ changeCount }} 处</span>
            </div>
            <el-button
              v-if="canWrite"
              type="primary"
              size="small"
              :disabled="changeCount === 0"
              @click="saveItemBindings"
            >
              保存所选变更
            </el-button>
          </div>
          <el-table :data="filteredItems" size="small" border stripe max-height="520">
            <el-table-column prop="itemCode" label="料号" width="150" fixed="left" />
            <el-table-column prop="itemName" label="名称" min-width="180" />
            <el-table-column label="产品族" width="120">
              <template #default="{ row }">{{ row.productFamilyId || '—' }}</template>
            </el-table-column>
            <el-table-column v-for="c in allCategories" :key="c.value" :label="c.label" min-width="200">
              <template #default="{ row }">
                <el-select
                  :model-value="bindingValue(row as ItemBinding, c.value as SlotKey)"
                  :disabled="!canWrite"
                  filterable
                  clearable
                  size="small"
                  style="width: 100%"
                  @change="(v: number) => setPending((row as ItemBinding).itemCode, c.value, v)"
                >
                  <el-option label="（回退族默认/不检）" :value="0" />
                  <el-option
                    v-for="p in plansFor(c.value)"
                    :key="p.id"
                    :label="`${p.planCode} v${p.version}`"
                    :value="p.id"
                  />
                </el-select>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- 4. 换版 -->
        <el-tab-pane label="批量换版" name="rebind">
          <p class="tip">把引用原版本的所有料号与族默认整体换到目标版本；目标版本须已发布且启用。</p>
          <el-form :inline="true" size="small">
            <el-form-item label="原版本">
              <el-select v-model="rebind.fromPlanId" filterable style="width: 240px">
                <el-option
                  v-for="p in board?.plans || []"
                  :key="p.id"
                  :label="`${p.planCode} v${p.version}（${p.statusText}）`"
                  :value="p.id"
                />
              </el-select>
            </el-form-item>
            <el-form-item label="目标版本">
              <el-select v-model="rebind.toPlanId" filterable style="width: 240px">
                <el-option
                  v-for="p in board?.plans || []"
                  :key="p.id"
                  :label="`${p.planCode} v${p.version}（${p.statusText}）`"
                  :value="p.id"
                />
              </el-select>
            </el-form-item>
            <el-form-item v-if="canWrite">
              <el-button
                type="danger"
                :disabled="!rebind.fromPlanId || !rebind.toPlanId || rebind.fromPlanId === rebind.toPlanId"
                @click="askRebind"
              >
                批量换版
              </el-button>
            </el-form-item>
          </el-form>
          <div v-if="confirmRebind" class="confirm-bar">
            <span>确认把所有引用原版本的料号与族默认换到目标版本？该操作不可自动撤销。</span>
            <el-button type="danger" size="small" @click="doRebind">确认换版</el-button>
            <el-button size="small" @click="confirmRebind = false">取消</el-button>
          </div>
        </el-tab-pane>
      </el-tabs>
    </el-card>

    <ResultPanel :ok="result.ok" :text="result.text" />
  </div>
</template>

<script setup lang="ts">
  import { computed, onMounted, reactive, ref } from 'vue';
  import { apiGet, apiPostJson, describeResult } from '../../../api/admin';
  import type {
    BindFamilyDefaultRequest,
    FamilyBinding,
    ItemBinding,
    PlanBindingBoard,
    PlanBindingResult,
    PlanOption,
    RebindRequest,
    SlotBinding,
  } from '../../../api/types';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import { formatTime, useIqcPage } from '../../../composables/useIqcPage';
  import '../../../styles/iqc.css';

  defineOptions({ name: 'IqcInspectPlanBindingPage' });

  const PREFIX = '/api/Basics/InspectPlanBinding';

  const { canWrite, who, limitTip, result, setResult, handle, loadCapability } = useIqcPage(PREFIX, {
    hint: '发布、绑定与换版按钮已隐藏。',
  });

  type SlotKey = 'visual' | 'function' | 'dimension';
  type Category = 'Visual' | 'Function' | 'Dimension';

  const allCategories = [
    { value: 'Visual', label: '外观' },
    { value: 'Function', label: '功能' },
    { value: 'Dimension', label: '测量' },
  ] as const;

  const loading = ref(false);
  const tab = ref('plans');
  const board = ref<PlanBindingBoard | null>(null);
  const itemFilter = ref('');
  const confirmRebind = ref(false);
  const pending = reactive<Record<string, number>>({});

  const familyForm = reactive<BindFamilyDefaultRequest>({
    familyType: 'Product',
    familyId: 0,
    category: 'Visual',
    planId: 0,
  });
  const rebind = reactive<RebindRequest>({ fromPlanId: 0, toPlanId: 0 });

  const categoriesForFamily = computed(() =>
    familyForm.familyType === 'Spec'
      ? allCategories.filter((c) => c.value === 'Dimension')
      : allCategories.filter((c) => c.value !== 'Dimension'),
  );

  const families = computed<FamilyBinding[]>(() =>
    familyForm.familyType === 'Spec' ? board.value?.specFamilies || [] : board.value?.productFamilies || [],
  );

  const filteredItems = computed<ItemBinding[]>(() => {
    const key = itemFilter.value.trim().toLowerCase();
    const list = board.value?.items || [];
    if (!key) return list;
    return list.filter(
      (i) => i.itemCode.toLowerCase().includes(key) || (i.itemName || '').toLowerCase().includes(key),
    );
  });

  const changeCount = computed(() => Object.keys(pending).length);

  function categoriesFor(familyType: string) {
    return familyType === 'Spec'
      ? allCategories.filter((c) => c.value === 'Dimension')
      : allCategories.filter((c) => c.value !== 'Dimension');
  }

  function slotLabel(slot?: SlotBinding): string {
    if (!slot || !slot.planId) return '（未指定）';
    return slot.planLabel || `#${slot.planId}`;
  }

  function plansFor(category: string): PlanOption[] {
    return (board.value?.plans || []).filter((p) => p.category === category && p.available);
  }

  function formatCategory(_row: unknown, _col: unknown, value: string): string {
    const found = allCategories.find((c) => c.value === value);
    return found?.label || value;
  }

  function formatTimeColumn(_row: unknown, _col: unknown, value: string): string {
    return formatTime(value);
  }

  function changeKey(itemCode: string, category: string): string {
    return `${itemCode}|${category}`;
  }

  function bindingValue(item: ItemBinding, category: SlotKey): number {
    const key = changeKey(item.itemCode, category);
    if (Object.prototype.hasOwnProperty.call(pending, key)) return pending[key] as number;
    return item[category]?.planId || 0;
  }

  function setPending(itemCode: string, category: string, value: number | null): void {
    const key = changeKey(itemCode, category);
    // 与当前值相同就撤销这次改动，避免「保存了但没有变化」
    const item = (board.value?.items || []).find((i) => i.itemCode === itemCode);
    const original = item?.[category as SlotKey]?.planId || 0;
    const next = Number(value || 0);
    if (next === original) delete pending[key];
    else pending[key] = next;
  }

  function resetFamily() {
    familyForm.familyId = 0;
    familyForm.category = familyForm.familyType === 'Spec' ? 'Dimension' : 'Visual';
    familyForm.planId = 0;
  }

  async function loadBoard() {
    try {
      const json = await apiGet<PlanBindingBoard>(`${PREFIX}/Board`);
      if (json.code !== 0) {
        setResult(false, json.message || '方案绑定数据读取失败');
        return;
      }
      board.value = json.data || null;
      for (const key of Object.keys(pending)) delete pending[key];
    } catch (e) {
      handle(e);
    }
  }

  async function publish(planId: number) {
    try {
      const json = await apiPostJson<PlanBindingResult>(`${PREFIX}/Publish`, { planId });
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) await loadBoard();
    } catch (e) {
      handle(e);
    }
  }

  async function saveFamilyDefault() {
    try {
      const payload: BindFamilyDefaultRequest = { ...familyForm };
      const json = await apiPostJson<PlanBindingResult>(`${PREFIX}/BindFamilyDefault`, payload);
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) await loadBoard();
    } catch (e) {
      handle(e);
    }
  }

  async function saveItemBindings() {
    const bindings = Object.entries(pending).map(([key, planId]) => {
      const [itemCode, category] = key.split('|');
      return { itemCode, category, planId };
    });
    if (bindings.length === 0) return;

    try {
      const json = await apiPostJson<PlanBindingResult>(`${PREFIX}/Bind`, { bindings });
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) await loadBoard();
    } catch (e) {
      handle(e);
    }
  }

  function askRebind() {
    confirmRebind.value = true;
  }

  async function doRebind() {
    confirmRebind.value = false;
    try {
      const json = await apiPostJson<PlanBindingResult>(`${PREFIX}/Rebind`, {
        fromPlanId: rebind.fromPlanId,
        toPlanId: rebind.toPlanId,
      });
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) await loadBoard();
    } catch (e) {
      handle(e);
    }
  }

  onMounted(async () => {
    loading.value = true;
    await loadCapability();
    await loadBoard();
    loading.value = false;
  });
</script>
