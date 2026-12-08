<!--
  料号维护（Doc/13 v2.0 §5.2，用户选 a）：自建 IQC 皮肤页。
  四组点选：产品分类（必选）+ 外观/尺寸/功能模板（外观必选），只列已发布模板。
-->
<template>
  <div class="iqc-page" v-loading="loading">
    <el-alert v-if="limitTip" type="warning" :closable="false" show-icon class="limit-tip" :title="limitTip" />

    <el-card shadow="never" class="card">
      <template #header>
        <div class="card-head">
          <span>料号维护</span>
          <span class="head-right">
            <span class="who">{{ who }}</span>
            <el-button size="small" :loading="loading" @click="loadBoard">刷新</el-button>
            <el-button v-if="canWrite" type="primary" size="small" @click="openNew">新建料号</el-button>
          </span>
        </div>
      </template>

      <p class="tip">
        产品分类与外观检验模板必选；尺寸/功能模板可选。模板只允许从「已发布 + 启用」版本中选择。
        修改模板槽位需要「配置方案」权限。
      </p>

      <div class="toolbar">
        <el-input v-model="filter" placeholder="筛选料号 / 名称 / 分类" clearable size="small" style="width: 280px" />
        <span class="total">共 {{ filtered.length }} 个料号</span>
      </div>

      <el-table :data="filtered" size="small" border stripe max-height="560">
        <el-table-column prop="itemCode" label="料号" width="150" fixed="left" />
        <el-table-column prop="itemName" label="名称" min-width="180" />
        <el-table-column prop="categoryName" label="产品分类" width="150">
          <template #default="{ row }">{{ row.categoryName || '未分类' }}</template>
        </el-table-column>
        <el-table-column prop="visualPlanTitle" label="外观模板" min-width="170">
          <template #default="{ row }">{{ planTitle(row.defaultVisualPlanId) }}</template>
        </el-table-column>
        <el-table-column label="尺寸模板" min-width="170">
          <template #default="{ row }">{{ planTitle(row.defaultDimensionPlanId) }}</template>
        </el-table-column>
        <el-table-column label="功能模板" min-width="170">
          <template #default="{ row }">{{ planTitle(row.defaultFunctionPlanId) }}</template>
        </el-table-column>
        <el-table-column label="启用" width="80">
          <template #default="{ row }">
            <el-tag :type="row.enable ? 'success' : 'info'" size="small">{{ row.enable ? '启用' : '停用' }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="230" fixed="right">
          <template #default="{ row }">
            <el-button v-if="canWrite" size="small" @click="openEdit(row as ItemMasterRow)">编辑</el-button>
            <el-button size="small" :disabled="!canBindPlans" @click="openPlans(row as ItemMasterRow)">模板</el-button>
            <el-button v-if="canWrite" size="small" type="warning" @click="toggle(row as ItemMasterRow)">
              {{ row.enable ? '停用' : '启用' }}
            </el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog v-model="editVisible" :title="form.id ? '编辑料号' : '新建料号'" width="520px">
      <el-form :model="form" label-width="100px" size="small">
        <el-form-item label="料号" required>
          <el-input v-model="form.itemCode" :disabled="!!form.id" maxlength="50" />
        </el-form-item>
        <el-form-item label="名称">
          <el-input v-model="form.itemName" maxlength="100" />
        </el-form-item>
        <el-form-item label="规格">
          <el-input v-model="form.specification" maxlength="100" />
        </el-form-item>
        <el-form-item label="单位">
          <el-input v-model="form.unit" maxlength="10" />
        </el-form-item>
        <el-form-item label="默认供应商">
          <el-input v-model="form.defaultSupplierCode" maxlength="50" />
        </el-form-item>
        <el-form-item label="产品分类" required>
          <el-select v-model="form.categoryId" filterable style="width: 100%" placeholder="请选择产品分类">
            <el-option v-for="c in board?.categories || []" :key="c.id" :label="c.name" :value="c.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.enable" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button size="small" @click="editVisible = false">取消</el-button>
        <el-button type="primary" size="small" :loading="saving" @click="save">保存</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="plansVisible" title="料号模板槽位" width="580px">
      <p class="tip">外观模板必选；0 = 该类不检（回退产品分类默认时由分类配置决定）。</p>
      <el-form label-width="110px" size="small">
        <el-form-item label="料号">
          <el-input :model-value="planForm.itemCode" readonly />
        </el-form-item>
        <el-form-item label="外观（必选）">
          <el-select v-model="planForm.visualPlanId" filterable clearable style="width: 100%">
            <el-option label="（不检外观）" :value="0" />
            <el-option v-for="p in plansFor('Visual')" :key="p.id" :label="planLabel(p)" :value="p.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="尺寸">
          <el-select v-model="planForm.dimensionPlanId" filterable clearable style="width: 100%">
            <el-option label="（不检尺寸）" :value="0" />
            <el-option v-for="p in plansFor('Dimension')" :key="p.id" :label="planLabel(p)" :value="p.id" />
          </el-select>
        </el-form-item>
        <el-form-item label="功能">
          <el-select v-model="planForm.functionPlanId" filterable clearable style="width: 100%">
            <el-option label="（不检功能）" :value="0" />
            <el-option v-for="p in plansFor('Function')" :key="p.id" :label="planLabel(p)" :value="p.id" />
          </el-select>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button size="small" @click="plansVisible = false">取消</el-button>
        <el-button type="primary" size="small" :loading="saving" @click="savePlans">保存绑定</el-button>
      </template>
    </el-dialog>

    <ResultPanel :ok="result.ok" :text="result.text" />
  </div>
</template>

<script setup lang="ts">
  import { computed, onMounted, reactive, ref } from 'vue';
  import { apiGet, apiPostJson, describeResult } from '../../../api/admin';
  import type {
    ItemMasterBoard,
    ItemMasterRow,
    ItemMasterSaveRequest,
    ItemPlanBindingRequest,
    PlanChoice,
  } from '../../../api/types';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import { useIqcPage } from '../../../composables/useIqcPage';
  import '../../../styles/iqc.css';

  defineOptions({ name: 'IqcItemMasterPage' });

  const PREFIX = '/api/Basics/ItemMaster';
  const { canWrite, who, limitTip, result, setResult, handle, loadCapability } = useIqcPage(PREFIX, {
    hint: '料号编辑与模板绑定按钮已隐藏。',
  });

  const loading = ref(false);
  const saving = ref(false);
  const filter = ref('');
  const board = ref<ItemMasterBoard | null>(null);
  const canBindPlans = ref(false);
  const editVisible = ref(false);
  const plansVisible = ref(false);
  const form = reactive<ItemMasterSaveRequest>({
    id: 0,
    itemCode: '',
    itemName: '',
    specification: '',
    unit: '',
    defaultSupplierCode: '',
    categoryId: 0,
    enable: true,
  });
  const planForm = reactive({
    itemCode: '',
    visualPlanId: 0,
    dimensionPlanId: 0,
    functionPlanId: 0,
  });

  const filtered = computed<ItemMasterRow[]>(() => {
    const key = filter.value.trim().toLowerCase();
    const list = board.value?.items || [];
    if (!key) return list;
    return list.filter(
      (i) =>
        i.itemCode.toLowerCase().includes(key) ||
        (i.itemName || '').toLowerCase().includes(key) ||
        (i.categoryName || '').toLowerCase().includes(key),
    );
  });

  function plansFor(category: string): PlanChoice[] {
    return (board.value?.plans || []).filter((p) => p.category === category);
  }

  function planLabel(p: PlanChoice): string {
    return `${p.planCode} v${p.version}`;
  }

  function planTitle(id: number): string {
    if (!id) return '—';
    const p = (board.value?.plans || []).find((x) => x.id === id);
    return p ? `${p.planCode} v${p.version}` : `#${id}`;
  }

  async function loadBoard() {
    try {
      const json = await apiGet<ItemMasterBoard>(`${PREFIX}/Board`);
      if (json.code !== 0) {
        setResult(false, json.message || '料号数据读取失败');
        return;
      }
      board.value = json.data || null;
      canBindPlans.value = !!json.data?.canBindPlans;
    } catch (e) {
      handle(e);
    }
  }

  function openNew() {
    Object.assign(form, {
      id: 0,
      itemCode: '',
      itemName: '',
      specification: '',
      unit: '',
      defaultSupplierCode: '',
      categoryId: 0,
      enable: true,
    });
    editVisible.value = true;
  }

  function openEdit(row: ItemMasterRow) {
    Object.assign(form, {
      id: row.id,
      itemCode: row.itemCode,
      itemName: row.itemName || '',
      specification: row.specification || '',
      unit: row.unit || '',
      defaultSupplierCode: row.defaultSupplierCode || '',
      categoryId: row.categoryId,
      enable: row.enable,
    });
    editVisible.value = true;
  }

  async function save() {
    if (!form.itemCode?.trim()) {
      setResult(false, '料号必填');
      return;
    }
    if (!form.categoryId) {
      setResult(false, '产品分类必选，请先新建分类');
      return;
    }
    saving.value = true;
    try {
      const json = await apiPostJson(`${PREFIX}/Save`, { ...form });
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) {
        editVisible.value = false;
        await loadBoard();
      }
    } catch (e) {
      handle(e);
    } finally {
      saving.value = false;
    }
  }

  function openPlans(row: ItemMasterRow) {
    Object.assign(planForm, {
      itemCode: row.itemCode,
      visualPlanId: row.defaultVisualPlanId,
      dimensionPlanId: row.defaultDimensionPlanId,
      functionPlanId: row.defaultFunctionPlanId,
    });
    plansVisible.value = true;
  }

  async function savePlans() {
    if (!planForm.visualPlanId) {
      setResult(false, '外观检验模板必选');
      return;
    }
    const bindings: ItemPlanBindingRequest[] = [
      { itemCode: planForm.itemCode, category: 'Visual', planId: planForm.visualPlanId || 0 },
      { itemCode: planForm.itemCode, category: 'Dimension', planId: planForm.dimensionPlanId || 0 },
      { itemCode: planForm.itemCode, category: 'Function', planId: planForm.functionPlanId || 0 },
    ];
    saving.value = true;
    try {
      const json = await apiPostJson(`${PREFIX}/BindPlans`, { bindings });
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) {
        plansVisible.value = false;
        await loadBoard();
      }
    } catch (e) {
      handle(e);
    } finally {
      saving.value = false;
    }
  }

  async function toggle(row: ItemMasterRow) {
    try {
      const json = await apiPostJson(`${PREFIX}/Toggle`, { id: row.id, enable: !row.enable });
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
