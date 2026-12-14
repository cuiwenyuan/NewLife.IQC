<script setup lang="ts">
/**
 * 料号分类与模板（业务 SPA `/item-master`，2026-12-08）。
 *
 * 为什么放到业务前端：检验员最清楚「这个料号该检什么」，但以前只有 Cube 后台能动这两件事，
 * 他们要么没有后台账号，要么得让 QE 代劳。这里把两件事拆开给到日常界面：
 *   1. 产品分类归属——行内下拉，选完即存（EnterResult 权限，检验员可改）；
 *   2. 三张模板槽位——弹窗里三个可搜索下拉（外观必选）。2026-12-08 拍板同样开放给检验员，
 *      后端每次绑定都写 ChangeLog，谁改的、改前改后都能查。
 *
 * 后端端点 `/api/Basics/ItemMaster/*` 与皮肤页共用同一套服务层校验，前端只做显隐与提示。
 */
import { onMounted, reactive, ref } from 'vue';
import { ElMessage, ElMessageBox } from 'element-plus';
import {
  bindItemPlans,
  getItemMasterBoard,
  saveItemMaster,
  toggleItemMaster,
} from '../api/itemMasterAdmin';
import { useAuthStore } from '../stores/auth';
import PlanSelect from '../components/PlanSelect.vue';
import DimensionSpecDrawer from '../components/DimensionSpecDrawer.vue';
import type {
  Category,
  ItemMasterAdminRowDto,
  PlanChoiceDto,
} from '../types/api';

const auth = useAuthStore();

const loading = ref(false);
const saving = ref(false);
const keyword = ref('');
const onlyUncategorized = ref(false);
const onlyMissingVisual = ref(false);
const board = ref<{
  items: ItemMasterAdminRowDto[];
  categories: { id: number; name: string }[];
  plans: PlanChoiceDto[];
  canBindPlans: boolean;
  totalCount: number;
  pageIndex: number;
  pageSize: number;
  uncategorizedCount: number;
  missingVisualCount: number;
}>({
  items: [],
  categories: [],
  plans: [],
  canBindPlans: false,
  totalCount: 0,
  pageIndex: 1,
  pageSize: 50,
  uncategorizedCount: 0,
  missingVisualCount: 0,
});

/** 服务端分页状态（2026-12-09）：料号数千条，整表加载会把浏览器渲染卡死。 */
const pageIndex = ref(1);
const pageSize = ref(50);

/** 正在保存分类的行（按料号记录，用于禁用单个下拉并显示 loading）。 */
const savingCategory = ref<Set<string>>(new Set());

const planDialog = reactive({
  visible: false,
  itemCode: '',
  itemName: '',
  visualPlanId: 0,
  dimensionPlanId: 0,
  functionPlanId: 0,
});

/** 尺寸规格抽屉（Doc/14 §7）：检验员随时给任意料号维护测量项标准值/偏差。 */
const specDrawer = reactive({
  visible: false,
  itemCode: '',
  itemName: '',
});

/**
 * 槽位文案：标题由后端按「料号例外 → 分类默认」解析后回带，`ownPlanId > 0` 说明是本料号例外，
 * 否则是分类默认（加后缀，让检验员知道改它要去分类页）。
 *
 * 以前拿「已发布候选池」反查标题，料号指向冻结版本时会显示成 `#123` —— 冻结版本继续生效，
 * 裸编号会让人误以为数据坏了。
 */
const slotText = (ownPlanId: number, title?: string | null): string => {
  if (!title) return ownPlanId > 0 ? `#${ownPlanId}` : '';
  return ownPlanId > 0 ? title : `${title}（分类默认）`;
};

// 关键字与两个筛选条件都交给服务端（下沉到 SQL），前端不再整表过滤：
// 「未分类 / 缺外观」的角标也改成服务端全量计数，否则分页后只剩当页数字，会误导。



/** 行内分类下拉的选项：已停用的分类不在下拉里，但当前值要能显示出来，否则会显示成空白。 */
function categoryOptionsFor(row: ItemMasterAdminRowDto): { id: number; name: string; disabled?: boolean }[] {
  const list = board.value.categories.map((c) => ({ id: c.id, name: c.name, disabled: false }));
  if (row.categoryId > 0 && !list.some((c) => c.id === row.categoryId)) {
    list.unshift({ id: row.categoryId, name: `${row.categoryName || `分类#${row.categoryId}`}（已停用）`, disabled: true });
  }
  return list;
}

async function loadBoard(): Promise<void> {
  loading.value = true;
  try {
    const data = await getItemMasterBoard({
      pageIndex: pageIndex.value,
      pageSize: pageSize.value,
      keyword: keyword.value.trim(),
      onlyUncategorized: onlyUncategorized.value,
      onlyMissingVisual: onlyMissingVisual.value,
    });
    board.value = {
      items: data.items ?? [],
      categories: data.categories ?? [],
      plans: data.plans ?? [],
      canBindPlans: !!data.canBindPlans,
      totalCount: data.totalCount ?? 0,
      pageIndex: data.pageIndex ?? pageIndex.value,
      pageSize: data.pageSize ?? pageSize.value,
      uncategorizedCount: data.uncategorizedCount ?? 0,
      missingVisualCount: data.missingVisualCount ?? 0,
    };
    pageIndex.value = board.value.pageIndex || pageIndex.value;
    pageSize.value = board.value.pageSize || pageSize.value;
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '料号数据读取失败');
  } finally {
    loading.value = false;
  }
}

/** 换页 / 改关键字或筛选：页码归 1 再取数（分页器自己的 current-change 直接走 loadBoard）。 */
async function reload(page = pageIndex.value): Promise<void> {
  pageIndex.value = page < 1 ? 1 : page;
  await loadBoard();
}

/**
 * 行内改产品分类：立即落库。
 * 只提交该行的完整字段（后端 SaveItem 是整行保存），避免把别处刚改的字段覆盖成空。
 */
async function changeCategory(row: ItemMasterAdminRowDto, categoryId: number): Promise<void> {
  if (!categoryId || categoryId === row.categoryId) return;
  if (savingCategory.value.has(row.itemCode)) return;

  savingCategory.value.add(row.itemCode);
  try {
    await saveItemMaster({
      id: row.id,
      itemCode: row.itemCode,
      itemName: row.itemName,
      specification: row.specification,
      unit: row.unit,
      defaultSupplierCode: row.defaultSupplierCode,
      categoryId,
      enable: row.enable,
    });
    const name = board.value.categories.find((c) => c.id === categoryId)?.name ?? `分类#${categoryId}`;
    ElMessage.success(`${row.itemCode} 已归入「${name}」`);
    await loadBoard();
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '保存失败');
    // 失败要把下拉还原成库里的值，否则界面显示新值、库里是旧值
    await loadBoard();
  } finally {
    savingCategory.value.delete(row.itemCode);
  }
}

function openPlans(row: ItemMasterAdminRowDto): void {
  planDialog.visible = true;
  planDialog.itemCode = row.itemCode;
  planDialog.itemName = row.itemName ?? '';
  planDialog.visualPlanId = row.defaultVisualPlanId;
  planDialog.dimensionPlanId = row.defaultDimensionPlanId;
  planDialog.functionPlanId = row.defaultFunctionPlanId;
}

/**
 * 打开尺寸规格抽屉。
 *
 * 不管该料号有没有配尺寸模板都放行：没模板时抽屉只读/只剩历史行，
 * 但「为什么没有可维护项」必须让用户自己看见，而不是点不动按钮却不知道原因。
 */
function openSpecs(row: ItemMasterAdminRowDto): void {
  specDrawer.visible = true;
  specDrawer.itemCode = row.itemCode;
  specDrawer.itemName = row.itemName ?? '';
}

async function savePlans(): Promise<void> {
  if (!planDialog.visualPlanId) {
    ElMessage.warning('外观检验模板必选（外观是硬必检项）');
    return;
  }

  const bindings = [
    { itemCode: planDialog.itemCode, category: 'Visual' as Category, planId: planDialog.visualPlanId },
    { itemCode: planDialog.itemCode, category: 'Dimension' as Category, planId: planDialog.dimensionPlanId },
    { itemCode: planDialog.itemCode, category: 'Function' as Category, planId: planDialog.functionPlanId },
  ];

  saving.value = true;
  try {
    const changed = await bindItemPlans(bindings);
    ElMessage.success(changed > 0 ? `已保存 ${planDialog.itemCode} 的模板` : '绑定与现状一致，未发生变更');
    planDialog.visible = false;
    await loadBoard();
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '模板绑定失败');
  } finally {
    saving.value = false;
  }
}

async function toggle(row: ItemMasterAdminRowDto): Promise<void> {
  try {
    await ElMessageBox.confirm(
      `${row.enable ? '停用' : '启用'}料号 ${row.itemCode}？停用后不再出现在建单下拉里。`,
      row.enable ? '停用料号' : '启用料号',
      { type: 'warning', confirmButtonText: '确认', cancelButtonText: '取消' },
    );
  } catch {
    return;
  }

  try {
    await toggleItemMaster(row.id, !row.enable);
    ElMessage.success(row.enable ? '已停用' : '已启用');
    await loadBoard();
  } catch (e) {
    ElMessage.error(e instanceof Error ? e.message : '启停失败');
  }
}

onMounted(loadBoard);
</script>

<template>
  <div class="item-master-page">
    <el-card shadow="never" v-loading="loading">
      <template #header>
        <div class="card-head">
          <div>
            <span class="card-title">料号分类与模板</span>
            <span class="card-sub">分类选完即存；模板点「模板」配置，外观必选；尺寸标准值/偏差点「尺寸规格」维护</span>
          </div>
          <div class="head-right">
            <el-button size="small" :loading="loading" @click="loadBoard">刷新</el-button>
          </div>
        </div>
      </template>

      <div class="toolbar">
        <el-input
          v-model="keyword"
          placeholder="料号 / 名称 / 规格 / 分类，回车查询"
          clearable
          style="width: 280px"
          size="small"
          @keyup.enter="reload(1)"
          @clear="reload(1)"
        />
        <el-checkbox v-model="onlyUncategorized" size="small" @change="reload(1)">
          只看未分类<span v-if="board.uncategorizedCount" class="badge">{{ board.uncategorizedCount }}</span>
        </el-checkbox>
        <el-checkbox v-model="onlyMissingVisual" size="small" @change="reload(1)">
          只看缺外观模板<span v-if="board.missingVisualCount" class="badge warn">{{ board.missingVisualCount }}</span>
        </el-checkbox>
        <span class="total">共 {{ board.totalCount }} 个料号</span>
      </div>

      <el-table :data="board.items" size="small" border stripe max-height="560">
        <el-table-column prop="itemCode" label="料号" width="150" fixed="left" show-overflow-tooltip />
        <el-table-column prop="itemName" label="名称" min-width="170" show-overflow-tooltip />
        <el-table-column prop="specification" label="规格" min-width="140" show-overflow-tooltip />
        <el-table-column label="物料组" width="100" show-overflow-tooltip>
          <template #default="{ row }">{{ (row as ItemMasterAdminRowDto).itemGroup || '—' }}</template>
        </el-table-column>

        <el-table-column label="产品分类" width="220">
          <template #default="{ row }">
            <el-select
              :model-value="(row as ItemMasterAdminRowDto).categoryId"
              size="small"
              filterable
              placeholder="未分类"
              style="width: 100%"
              :loading="savingCategory.has((row as ItemMasterAdminRowDto).itemCode)"
              :disabled="savingCategory.has((row as ItemMasterAdminRowDto).itemCode)"
              @update:model-value="(v: number) => changeCategory(row as ItemMasterAdminRowDto, v)"
            >
              <el-option
                v-for="c in categoryOptionsFor(row as ItemMasterAdminRowDto)"
                :key="c.id"
                :label="c.name"
                :value="c.id"
                :disabled="c.disabled"
              />
            </el-select>
          </template>
        </el-table-column>

        <el-table-column label="外观模板" min-width="160">
          <template #default="{ row }">
            <el-tag
              v-if="!slotText((row as ItemMasterAdminRowDto).defaultVisualPlanId, (row as ItemMasterAdminRowDto).visualPlanTitle)"
              type="danger"
              size="small"
              effect="plain"
            >
              未配置·不可建单
            </el-tag>
            <span v-else>{{ slotText((row as ItemMasterAdminRowDto).defaultVisualPlanId, (row as ItemMasterAdminRowDto).visualPlanTitle) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="尺寸模板" min-width="150">
          <template #default="{ row }">
            <span class="muted">{{ slotText((row as ItemMasterAdminRowDto).defaultDimensionPlanId, (row as ItemMasterAdminRowDto).dimensionPlanTitle) || '不检' }}</span>
          </template>
        </el-table-column>
        <el-table-column label="功能模板" min-width="150">
          <template #default="{ row }">
            <span class="muted">{{ slotText((row as ItemMasterAdminRowDto).defaultFunctionPlanId, (row as ItemMasterAdminRowDto).functionPlanTitle) || '不检' }}</span>
          </template>
        </el-table-column>

        <el-table-column label="状态" width="80">
          <template #default="{ row }">
            <el-tag :type="(row as ItemMasterAdminRowDto).enable ? 'success' : 'info'" size="small">
              {{ (row as ItemMasterAdminRowDto).enable ? '启用' : '停用' }}
            </el-tag>
          </template>
        </el-table-column>

        <el-table-column label="操作" width="236" fixed="right">
          <template #default="{ row }">
            <el-button
              size="small"
              type="primary"
              plain
              :disabled="!board.canBindPlans"
              @click="openPlans(row as ItemMasterAdminRowDto)"
            >
              模板
            </el-button>
            <el-button size="small" plain @click="openSpecs(row as ItemMasterAdminRowDto)">尺寸规格</el-button>
            <el-button size="small" @click="toggle(row as ItemMasterAdminRowDto)">
              {{ (row as ItemMasterAdminRowDto).enable ? '停用' : '启用' }}
            </el-button>
          </template>
        </el-table-column>
      </el-table>

      <p v-if="!board.canBindPlans" class="tip">
        当前账号没有「录入检验结果」权限，模板按钮已禁用；分类归属也需相应权限才能保存。
      </p>

      <!--
        分页条固定在卡片底部（与检验历史、日志、工作台等页同一位置与样式）。
        走正常文档流，不 sticky / 不 fixed：表格自带 max-height 内部滚动，
        分页条在表格下方独立成行，永远不会盖住最后一行数据。
      -->
      <div class="pager">
        <el-pagination
          v-model:current-page="pageIndex"
          v-model:page-size="pageSize"
          :total="board.totalCount"
          :page-sizes="[20, 50, 100, 200]"
          layout="sizes, prev, pager, next, jumper"
          background
          small
          @current-change="() => loadBoard()"
          @size-change="() => reload(1)"
        />
      </div>
    </el-card>

    <el-dialog v-model="planDialog.visible" title="模板槽位" width="620px">
      <p class="tip">
        外观模板必选；尺寸/功能留空 = 回退产品分类默认。方案库可能上百个版本，
        下拉支持按「编码 / 版本 / 类别」空格分词搜索，如 <code>PV v2</code>。
      </p>
      <el-form label-width="110px" size="small">
        <el-form-item label="料号">
          <el-input :model-value="`${planDialog.itemCode} ${planDialog.itemName}`" readonly />
        </el-form-item>
        <el-form-item label="外观（必选）">
          <PlanSelect
            v-model="planDialog.visualPlanId"
            :plans="board.plans"
            category="Visual"
            show-count
            placeholder="搜索外观模板，如 PV v2"
          />
        </el-form-item>
        <el-form-item label="尺寸">
          <PlanSelect
            v-model="planDialog.dimensionPlanId"
            :plans="board.plans"
            category="Dimension"
            empty-label="（不检尺寸 / 回退分类默认）"
            clearable
            show-count
            placeholder="搜索尺寸模板，如 PD v3"
          />
        </el-form-item>
        <el-form-item label="功能">
          <PlanSelect
            v-model="planDialog.functionPlanId"
            :plans="board.plans"
            category="Function"
            empty-label="（不检功能 / 回退分类默认）"
            clearable
            show-count
            placeholder="搜索功能模板，如 PF v2"
          />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button size="small" @click="planDialog.visible = false">取消</el-button>
        <el-button type="primary" size="small" :loading="saving" @click="savePlans">保存绑定</el-button>
      </template>
    </el-dialog>

    <!-- 尺寸规格维护：模板决定「该配哪些测量项」，抽屉里填标准值/偏差（Doc/14 §7） -->
    <DimensionSpecDrawer
      v-model="specDrawer.visible"
      :item-code="specDrawer.itemCode"
      :can-edit="board.canBindPlans"
      @changed="loadBoard"
    />
  </div>
</template>

<style scoped>
.item-master-page {
  max-width: 1440px;
  margin: 0 auto;
}
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
}
.card-title {
  font-size: 16px;
  font-weight: 600;
}
.card-sub {
  margin-left: 12px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.toolbar {
  display: flex;
  align-items: center;
  gap: 16px;
  margin-bottom: 12px;
  flex-wrap: wrap;
}
.total {
  margin-left: auto;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.badge {
  margin-left: 4px;
  padding: 0 6px;
  border-radius: 8px;
  background: var(--el-fill-color);
  color: var(--el-text-color-regular);
  font-size: 11px;
}
.badge.warn {
  background: var(--el-color-danger-light-9);
  color: var(--el-color-danger);
}
/* 服务端分页器：放在表格上方右对齐，避免几千条时用户误以为没有分页 */
.pager {
  display: flex;
  justify-content: flex-end;
  margin-top: 14px;
}
.muted {
  color: var(--el-text-color-secondary);
}
.tip {
  margin: 10px 0 0;
  color: var(--el-text-color-secondary);
  font-size: 12px;
  line-height: 1.6;
}
</style>
