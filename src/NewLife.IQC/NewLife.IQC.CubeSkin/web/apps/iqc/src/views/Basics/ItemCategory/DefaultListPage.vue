<!--
  产品分类维护（Doc/13）：检验员维护分类名称/备注/启停；
  QE 单独绑定分类上的三张默认模板（canBindPlans 能力位来自 Board）。
-->
<template>
  <div class="iqc-page" v-loading="loading">
    <el-alert v-if="limitTip" type="warning" :closable="false" show-icon class="limit-tip" :title="limitTip" />

    <el-card shadow="never" class="card">
      <template #header>
        <div class="card-head">
          <span>产品分类</span>
          <span class="head-right">
            <span class="who">{{ who }}</span>
            <el-button size="small" :loading="loading" @click="loadBoard">刷新</el-button>
            <el-button v-if="canWrite" type="primary" size="small" @click="openNew">新建分类</el-button>
          </span>
        </div>
      </template>

      <p class="tip">
        分类比 LN 物料组更细，由检验员自行维护。分类名称即业务码（唯一）；产品分类与外观模板在料号维护页为必选。
      </p>

      <el-table :data="board?.categories || []" size="small" border stripe>
        <el-table-column prop="name" label="分类名称" min-width="160" />
        <el-table-column prop="remark" label="备注" min-width="140" show-overflow-tooltip>
          <template #default="{ row }">{{ row.remark || '—' }}</template>
        </el-table-column>
        <el-table-column prop="sortCode" label="排序" width="80" sortable :sort-method="sortByCode" />
        <el-table-column prop="itemCount" label="料号数" width="90" />
        <el-table-column label="默认外观模板" min-width="180">
          <template #default="{ row }">{{ row.visualPlanTitle || '—' }}</template>
        </el-table-column>
        <el-table-column label="默认尺寸模板" min-width="180">
          <template #default="{ row }">{{ row.dimensionPlanTitle || '—' }}</template>
        </el-table-column>
        <el-table-column label="默认功能模板" min-width="180">
          <template #default="{ row }">{{ row.functionPlanTitle || '—' }}</template>
        </el-table-column>
        <el-table-column label="启用" width="80">
          <template #default="{ row }">
            <el-tag :type="row.enable ? 'success' : 'info'" size="small">{{ row.enable ? '启用' : '停用' }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="240" fixed="right">
          <template #default="{ row }">
            <el-button v-if="canWrite" size="small" @click="openEdit(row as ItemCategoryRow)">改名/备注</el-button>
            <el-button
              v-if="canBindPlans"
              size="small"
              @click="openPlans(row as ItemCategoryRow)"
            >
              模板
            </el-button>
            <el-button v-if="canWrite" size="small" type="warning" @click="toggle(row as ItemCategoryRow)">
              {{ row.enable ? '停用' : '启用' }}
            </el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog v-model="editVisible" :title="form.id ? '编辑分类' : '新建分类'" width="460px">
      <el-form :model="form" label-width="90px" size="small">
        <el-form-item label="分类名称" required>
          <el-input v-model="form.name" maxlength="50" placeholder="例如：精密结构件" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="form.remark" type="textarea" :rows="2" maxlength="200" />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.enable" />
        </el-form-item>
        <el-form-item label="排序">
          <el-input-number v-model="form.sortCode" :min="0" controls-position="right" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button size="small" @click="editVisible = false">取消</el-button>
        <el-button type="primary" size="small" :loading="saving" @click="save">保存</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="plansVisible" title="分类默认模板" width="560px">
      <p class="tip">
        只允许选择「已发布 + 启用」且类别匹配的模板。留空 = 该类不统一指定（由料号自行绑定）。
        方案库按类别可达上百个版本，下拉支持按「编码 / 版本 / 类别」空格分词搜索。
      </p>
      <el-form label-width="110px" size="small">
        <el-form-item label="分类">
          <el-input :model-value="planForm?.name || ''" readonly />
        </el-form-item>
        <el-form-item label="外观模板">
          <PlanSelect
            v-model="planForm.visualPlanId"
            :plans="board?.plans || []"
            category="Visual"
            empty-label="（该类不统一指定）"
            clearable
            show-count
            placeholder="搜索外观模板，如 PV v2"
          />
        </el-form-item>
        <el-form-item label="尺寸模板">
          <PlanSelect
            v-model="planForm.dimensionPlanId"
            :plans="board?.plans || []"
            category="Dimension"
            empty-label="（该类不检尺寸）"
            clearable
            show-count
            placeholder="搜索尺寸模板，如 PD v3"
          />
        </el-form-item>
        <el-form-item label="功能模板">
          <PlanSelect
            v-model="planForm.functionPlanId"
            :plans="board?.plans || []"
            category="Function"
            empty-label="（该类不检功能）"
            clearable
            show-count
            placeholder="搜索功能模板，如 PF v2"
          />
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
  import { onMounted, reactive, ref } from 'vue';
  import { apiGet, apiPostJson, describeResult } from '../../../api/admin';
  import type {
    ItemCategoryBoard,
    ItemCategoryPlanRequest,
    ItemCategoryRow,
    ItemCategorySaveRequest,
  } from '../../../api/types';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import PlanSelect from '../../../components/PlanSelect.vue';
  import { useIqcPage } from '../../../composables/useIqcPage';
  import '../../../styles/iqc.css';

  defineOptions({ name: 'IqcItemCategoryPage' });

  // 排序列走数字比较，避免 Element Plus 默认字典序把 10 排在 2 前面
  function sortByCode(a: ItemCategoryRow, b: ItemCategoryRow) {
    return (a.sortCode || 0) - (b.sortCode || 0);
  }

  const PREFIX = '/api/Basics/ItemCategory';
  const { canWrite, who, limitTip, result, setResult, handle, loadCapability } = useIqcPage(PREFIX, {
    hint: '分类维护与模板绑定按钮已隐藏。',
  });

  const loading = ref(false);
  const saving = ref(false);
  const board = ref<ItemCategoryBoard | null>(null);
  const canBindPlans = ref(false);
  const editVisible = ref(false);
  const plansVisible = ref(false);
  const form = reactive<ItemCategorySaveRequest>({ name: '', remark: '', enable: true, sortCode: 0 });
  const planForm = reactive<ItemCategoryPlanRequest & { name: string }>({
    id: 0,
    name: '',
    visualPlanId: 0,
    dimensionPlanId: 0,
    functionPlanId: 0,
  });

  async function loadBoard() {
    try {
      const json = await apiGet<ItemCategoryBoard>(`${PREFIX}/Board`);
      if (json.code !== 0) {
        setResult(false, json.message || '产品分类读取失败');
        return;
      }
      board.value = json.data || null;
      canBindPlans.value = !!json.data?.canBindPlans;
    } catch (e) {
      handle(e);
    }
  }

  function openNew() {
    Object.assign(form, { id: 0, name: '', remark: '', enable: true, sortCode: 0 });
    editVisible.value = true;
  }

  function openEdit(row: ItemCategoryRow) {
    Object.assign(form, { id: row.id, name: row.name, remark: row.remark || '', enable: row.enable, sortCode: row.sortCode });
    editVisible.value = true;
  }

  async function save() {
    if (!form.name?.trim()) {
      setResult(false, '产品分类名称必填');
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

  function openPlans(row: ItemCategoryRow) {
    Object.assign(planForm, {
      id: row.id,
      name: row.name,
      visualPlanId: row.defaultVisualPlanId,
      dimensionPlanId: row.defaultDimensionPlanId,
      functionPlanId: row.defaultFunctionPlanId,
    });
    plansVisible.value = true;
  }

  async function savePlans() {
    saving.value = true;
    try {
      const json = await apiPostJson(`${PREFIX}/BindPlans`, {
        id: planForm.id,
        visualPlanId: planForm.visualPlanId || 0,
        dimensionPlanId: planForm.dimensionPlanId || 0,
        functionPlanId: planForm.functionPlanId || 0,
      } satisfies ItemCategoryPlanRequest);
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

  async function toggle(row: ItemCategoryRow) {
    try {
      const json = await apiPostJson(`${PREFIX}/SetEnable`, { id: row.id, enable: !row.enable },
        row.enable ? 'Disable' : 'Enable');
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
