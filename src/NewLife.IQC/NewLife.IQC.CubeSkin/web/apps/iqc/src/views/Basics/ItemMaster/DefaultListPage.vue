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
        料号级模板绑定与检验录入同权限（检验员可改），每次变更都写变更日志。
      </p>

      <div class="toolbar">
        <div class="left">
          <el-input
            v-model="keyword"
            placeholder="料号 / 名称 / 分类，回车查询"
            clearable
            size="small"
            style="width: 300px"
            @keyup.enter="reload(1)"
            @clear="reload(1)"
          />
          <span class="total">共 {{ totalCount }} 个料号</span>
        </div>
      </div>

      <el-table :data="board?.items || []" size="small" border stripe max-height="560">
        <el-table-column prop="itemCode" label="料号" width="150" fixed="left" />
        <el-table-column prop="itemName" label="名称" min-width="180" />
        <el-table-column prop="itemGroup" label="物料组" width="110" show-overflow-tooltip>
          <template #default="{ row }">{{ row.itemGroup || '—' }}</template>
        </el-table-column>
        <el-table-column prop="categoryName" label="产品分类" width="150">
          <template #default="{ row }">{{ row.categoryName || '未分类' }}</template>
        </el-table-column>
        <el-table-column label="外观模板" min-width="170">
          <template #default="{ row }">
            <span v-if="slotText(row.defaultVisualPlanId, row.visualPlanTitle)">{{ slotText(row.defaultVisualPlanId, row.visualPlanTitle) }}</span>
            <el-tag v-else type="danger" size="small" effect="plain">未配置</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="尺寸模板" min-width="170">
          <template #default="{ row }">{{ slotText(row.defaultDimensionPlanId, row.dimensionPlanTitle) || '不检' }}</template>
        </el-table-column>
        <el-table-column label="功能模板" min-width="170">
          <template #default="{ row }">{{ slotText(row.defaultFunctionPlanId, row.functionPlanTitle) || '不检' }}</template>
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

      <!-- 服务端分页（2026-12-09）：料号数千条，整表加载会把浏览器渲染卡死 -->
      <div class="pager">
        <el-pagination
          v-model:current-page="pageIndex"
          v-model:page-size="pageSize"
          :total="totalCount"
          :page-sizes="[20, 50, 100, 200]"
          layout="total, sizes, prev, pager, next, jumper"
          background
          small
          @current-change="() => loadBoard()"
          @size-change="() => reload(1)"
        />
      </div>
    </el-card>

    <el-dialog v-model="editVisible" :title="form.id ? '编辑料号' : '新建料号'" width="520px">
      <el-form :model="form" label-width="100px" size="small">
        <el-form-item label="料号" required>
          <el-input v-model="form.itemCode" :disabled="!!form.id" maxlength="50" />
        </el-form-item>
        <el-form-item v-if="form.id" label="物料组">
          <!-- LN 物料组编码由 ERP/OA 同步下发，页面只读展示；不在保存提交里，不会被覆盖 -->
          <el-input :model-value="editingItemGroup || '（由 ERP/OA 同步下发）'" readonly />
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
      <p class="tip">
        外观模板必选；尺寸/功能留空 = 回退产品分类默认。方案库按类别可达上百个版本，
        下拉支持按「编码 / 版本 / 类别」空格分词搜索（如 <code>PV v2</code>）。
      </p>
      <el-form label-width="110px" size="small">
        <el-form-item label="料号">
          <el-input :model-value="planForm.itemCode" readonly />
        </el-form-item>
        <el-form-item label="外观（必选）">
          <PlanSelect
            v-model="planForm.visualPlanId"
            :plans="board?.plans || []"
            category="Visual"
            show-count
            placeholder="搜索外观模板，如 PV v2"
          />
        </el-form-item>
        <el-form-item label="尺寸">
          <PlanSelect
            v-model="planForm.dimensionPlanId"
            :plans="board?.plans || []"
            category="Dimension"
            empty-label="（不检尺寸）"
            clearable
            show-count
            placeholder="搜索尺寸模板，如 PD v3"
          />
        </el-form-item>
        <el-form-item label="功能">
          <PlanSelect
            v-model="planForm.functionPlanId"
            :plans="board?.plans || []"
            category="Function"
            empty-label="（不检功能）"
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
    ItemMasterBoard,
    ItemMasterRow,
    ItemMasterSaveRequest,
    ItemPlanBindingRequest,
  } from '../../../api/types';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import PlanSelect from '../../../components/PlanSelect.vue';
  import { useIqcPage } from '../../../composables/useIqcPage';
  import '../../../styles/iqc.css';

  defineOptions({ name: 'IqcItemMasterPage' });

  const PREFIX = '/api/Basics/ItemMaster';
  const { canWrite, who, limitTip, result, setResult, handle, loadCapability } = useIqcPage(PREFIX, {
    hint: '料号编辑与模板绑定按钮已隐藏。',
  });

  const loading = ref(false);
  const saving = ref(false);
  /** 服务端分页状态（2026-12-09）：料号数千条，整表加载会把浏览器渲染卡死。 */
  const keyword = ref('');
  const pageIndex = ref(1);
  const pageSize = ref(50);
  const totalCount = ref(0);
  const board = ref<ItemMasterBoard | null>(null);
  const canBindPlans = ref(false);
  const editVisible = ref(false);
  /** 正在编辑的料号的 LN 物料组编码（只读展示，不参与保存提交）。 */
  const editingItemGroup = ref('');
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

  /**
   * 槽位文案：标题由后端按「料号例外 → 分类默认」解析后回带。
   * 不再拿「已发布候选池」反查——料号指向冻结版本时那样会显示成 `#123`，而冻结版本是继续生效的。
   */
  function slotText(ownPlanId: number, title?: string): string {
    if (!title) return ownPlanId > 0 ? `#${ownPlanId}` : '';
    return ownPlanId > 0 ? title : `${title}（分类默认）`;
  }

  /** 取当页料号 + 选项包。关键字与筛选条件都交给服务端，前端不再整表过滤。 */
  async function loadBoard() {
    try {
      const params = new URLSearchParams({
        pageIndex: String(pageIndex.value),
        pageSize: String(pageSize.value),
        keyword: keyword.value.trim(),
      });
      const json = await apiGet<ItemMasterBoard>(`${PREFIX}/Board?${params.toString()}`);
      if (json.code !== 0) {
        setResult(false, json.message || '料号数据读取失败');
        return;
      }
      board.value = json.data || null;
      canBindPlans.value = !!json.data?.canBindPlans;
      totalCount.value = json.data?.totalCount ?? 0;
      pageIndex.value = json.data?.pageIndex || pageIndex.value;
      pageSize.value = json.data?.pageSize || pageSize.value;
    } catch (e) {
      handle(e);
    }
  }

  /** 换页 / 改关键字：页码归 1 再取数。 */
  async function reload(page = pageIndex.value) {
    pageIndex.value = page < 1 ? 1 : page;
    loading.value = true;
    try {
      await loadBoard();
    } finally {
      loading.value = false;
    }
  }

  function openNew() {
    editingItemGroup.value = '';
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
    editingItemGroup.value = row.itemGroup || '';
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
