<!--
  检验方案绑定（Doc/13、Doc/21）：菜单 Section 覆盖入口。
  一次取整屏 Board，写操作按「发布 / 分类默认 / 料号模板 / 换版」拆成四个 JSON 动作。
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
          <div>
            <span>检验方案绑定</span>
            <span class="head-sub">QE 批量运维（发布 / 批量设模板 / 换版）；日常单条维护请到「物料主数据」或业务端「料号分类与模板」</span>
          </div>
          <span class="head-right">
            <span class="who">{{ who }}</span>
            <span class="updated">数据截至 {{ formatTime(board?.serverTime) }}</span>
            <el-button size="small" :loading="loading" @click="loadBoard(true)">刷新</el-button>
          </span>
        </div>
      </template>

      <el-tabs v-model="tab">
        <!-- 1. 方案库 -->
        <el-tab-pane label="方案库" name="plans">
          <p class="tip">
            只有「已发布 + 启用」的方案版本可被料号或产品分类引用；发布同编码新版本会自动冻结旧版本。
            也可在「检验方案」列表行内直接发布。
          </p>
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

        <!-- 2. 产品分类默认 -->
        <el-tab-pane label="产品分类默认" name="categories">
          <p class="tip">
            产品分类承载三张默认模板；料号级设置（料号模板）优先于分类默认。分类及默认模板的维护请到
            <router-link to="/Basics/ItemCategory">「产品分类」页</router-link>。
          </p>
          <el-table :data="board?.categories || []" size="small" border stripe>
            <el-table-column prop="name" label="产品分类" min-width="180" />
            <el-table-column label="当前默认模板" min-width="360">
              <template #default="{ row }">
                <span v-for="c in allCategories" :key="c.value" class="tag">
                  {{ c.label }}：{{ slotLabel(row[c.value.toLowerCase() as SlotKey]) }}
                </span>
              </template>
            </el-table-column>
          </el-table>
        </el-tab-pane>

        <!-- 3. 料号模板（原「料号例外」：用户视角就是料号级模板设置，2026-12-09 用户拍板改名） -->
        <el-tab-pane label="料号模板" name="items">
          <div class="toolbar">
            <div class="left">
              <el-input
                v-model="itemKeyword"
                placeholder="料号 / 名称，回车查询"
                clearable
                size="small"
                style="width: 260px"
                @keyup.enter="reload(1)"
                @clear="reload(1)"
              />
              <span class="total">共 {{ totalCount }} 个料号，待保存 {{ changeCount }} 处</span>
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
          <el-table :data="board?.items || []" size="small" border stripe max-height="520">
            <el-table-column prop="itemCode" label="料号" width="150" fixed="left" />
            <el-table-column prop="itemName" label="名称" min-width="180" />
            <el-table-column label="产品分类" width="150">
              <template #default="{ row }">{{ row.categoryName || '未分类' }}</template>
            </el-table-column>
            <el-table-column v-for="c in allCategories" :key="c.value" :label="c.label" min-width="200">
              <template #default="{ row }">
                <PlanSelect
                  :model-value="bindingValue(row as ItemBinding, c.value as SlotKey)"
                  :plans="board?.plans || []"
                  :category="c.value"
                  empty-label="（回退分类默认/不检）"
                  size="small"
                  :disabled="!canWrite"
                  bindable-only
                  clearable
                  placeholder="搜编码或版本"
                  @update:model-value="(v: number) => setPending((row as ItemBinding).itemCode, c.value, v)"
                />
              </template>
            </el-table-column>
          </el-table>

          <!-- 服务端分页（2026-12-09）：料号数千条，整屏返回会让页面直接卡死 -->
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
          <p class="tip small">换页不会丢弃「待保存」的改动；点右上角「刷新」才会放弃未保存的修改。</p>
        </el-tab-pane>

        <!-- 4. 换版 -->
        <el-tab-pane label="批量换版" name="rebind">
          <p class="tip">把引用原版本的所有料号与产品分类默认整体换到目标版本；目标版本须已发布且启用。</p>
          <el-form :inline="true" size="small">
            <el-form-item label="原版本">
              <PlanSelect
                v-model="rebind.fromPlanId"
                :plans="board?.plans || []"
                with-status
                show-count
                placeholder="搜索编码或版本（含已冻结）"
                style="width: 260px"
              />
            </el-form-item>
            <el-form-item label="目标版本">
              <PlanSelect
                v-model="rebind.toPlanId"
                :plans="board?.plans || []"
                with-status
                show-count
                placeholder="搜索编码或版本（含已冻结）"
                style="width: 260px"
              />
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
            <span>确认把所有引用原版本的料号与产品分类默认换到目标版本？该操作不可自动撤销。</span>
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
    CategoryBinding,
    ItemBinding,
    PlanBindingBoard,
    PlanBindingResult,
    RebindRequest,
    SlotBinding,
  } from '../../../api/types';
  import ResultPanel from '../../../components/ResultPanel.vue';
  import PlanSelect from '../../../components/PlanSelect.vue';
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
  /** 服务端分页状态（2026-12-09）：料号数千条，整屏返回会让页面卡死。 */
  const itemKeyword = ref('');
  const pageIndex = ref(1);
  const pageSize = ref(50);
  const totalCount = ref(0);
  const confirmRebind = ref(false);
  const pending = reactive<Record<string, number>>({});

  const rebind = reactive<RebindRequest>({ fromPlanId: 0, toPlanId: 0 });

  const changeCount = computed(() => Object.keys(pending).length);

  function slotLabel(slot?: SlotBinding): string {
    if (!slot || !slot.planId) return '（未指定）';
    const label = slot.planLabel || `#${slot.planId}`;
    // 已冻结的历史版本仍能继续解析（换版不打断存量料号），标出来免得 QE 误以为失效
    return slot.planStatus === 'Freezed' ? `${label}（已冻结·仍生效）` : label;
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

  /**
   * 取当页料号 + 方案库 + 分类默认。
   * @param clearPending 是否丢弃未保存的改动：只有「刷新」和写操作成功后才清，
   *   翻页/搜索必须保留——否则用户翻页就静默丢改动（分页前整屏一页，没这个坑）。
   */
  async function loadBoard(clearPending = false) {
    try {
      const params = new URLSearchParams({
        pageIndex: String(pageIndex.value),
        pageSize: String(pageSize.value),
        keyword: itemKeyword.value.trim(),
      });
      const json = await apiGet<PlanBindingBoard>(`${PREFIX}/Board?${params.toString()}`);
      if (json.code !== 0) {
        setResult(false, json.message || '检验方案绑定数据读取失败');
        return;
      }
      board.value = json.data || null;
      totalCount.value = json.data?.totalCount ?? 0;
      pageIndex.value = json.data?.pageIndex || pageIndex.value;
      pageSize.value = json.data?.pageSize || pageSize.value;
      if (clearPending) for (const key of Object.keys(pending)) delete pending[key];
    } catch (e) {
      handle(e);
    }
  }

  /** 换页 / 改关键字：页码归 1 再取数，未保存的改动保留。 */
  async function reload(page = pageIndex.value) {
    pageIndex.value = page < 1 ? 1 : page;
    loading.value = true;
    try {
      await loadBoard();
    } finally {
      loading.value = false;
    }
  }

  async function publish(planId: number) {
    try {
      const json = await apiPostJson<PlanBindingResult>(`${PREFIX}/Publish`, { planId });
      const r = describeResult(json);
      setResult(r.ok, r.text);
      if (r.ok) await loadBoard(true);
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
      if (r.ok) await loadBoard(true);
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
      if (r.ok) await loadBoard(true);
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
