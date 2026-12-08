<!--
  检验方案版本选择器（Doc/13 §5）。

  为什么不用裸 el-select：方案库按「每类几十上百个版本」增长，原生 filterable 只能按整串 label
  做子串匹配，滚不动也找不准。这里补四件事：
    1. 空格分词、逐词 AND 匹配（编码 / 版本 / 类别都能搜，如「外观 v2」「PV 3」）；
    2. 结果封顶（默认 50 条）+ 剩余条数提示，避免上千节点一次性渲染卡顿；
    3. 当前值不在候选池时补一条只读孤儿项，避免历史上指向冻结/停用版本时显示空白；
    4. 可选「空值项」文案（（不检尺寸） /（回退分类默认））与状态后缀，各页语义不同。
-->
<template>
  <div class="plan-select">
    <el-select
      :model-value="modelValue"
      :placeholder="placeholder"
      :disabled="disabled"
      :size="size"
      :clearable="clearable"
      filterable
      :filter-method="onFilter"
      style="width: 100%"
      @update:model-value="onPick"
      @visible-change="onVisibleChange"
    >
      <el-option v-if="emptyLabel" :label="emptyLabel" :value="0" />
      <el-option v-if="orphanId > 0" :label="`#${orphanId}（版本不可用，请重选）`" :value="orphanId" disabled />
      <el-option
        v-for="p in visible"
        :key="p.id"
        :label="optionLabel(p)"
        :value="p.id"
        :disabled="!selectable(p)"
      />
      <el-option v-if="restCount > 0" :label="`… 另有 ${restCount} 个匹配，继续输入可缩小范围`" :value="MoreToken" disabled />
      <el-option v-if="empty && restCount === 0" label="无匹配模板" :value="NoMatchToken" disabled />
    </el-select>

    <div v-if="showCount && pool.length > 0" class="plan-select-count">
      共 {{ pool.length }} 个{{ categoryLabel }}模板<template v-if="keyword.trim()">，匹配 {{ matched.length }} 个</template>
    </div>
  </div>
</template>

<script setup lang="ts">
  import { computed, ref } from 'vue';
  import type { PlanOptionLike } from '../api/types';

  defineOptions({ name: 'IqcPlanSelect' });

  /** 提示项哨兵值：disabled，不会被选中，仅用于占位说明。 */
  const MoreToken = -999001;
  const NoMatchToken = -999002;

  const props = withDefaults(
    defineProps<{
      modelValue: number;
      /** 全量方案列表；组件内部按 category 过滤，调用方无需预筛。 */
      plans: PlanOptionLike[];
      /** 模板类别；留空表示不过滤（批量换版需要跨类别选历史版本）。 */
      category?: string;
      /** 空值项文案，如「（不检尺寸）」；不传则不提供空值选项。 */
      emptyLabel?: string;
      /** label 是否带状态后缀（批量换版要区分已发布/已冻结）。 */
      withStatus?: boolean;
      /**
       * 只允许选「可新绑定」的版本（已发布 + 启用）。
       * 已冻结/停用的历史版本仍会列出但置灰——它们继续生效，只是不能再被新绑定，
       * 这样用户能看到「当前绑的是什么、为什么是灰的」，而不是凭空消失。
       */
      bindableOnly?: boolean;
      /** 是否显示「共 N 个」提示行（弹窗里用，表格单元格里关）。 */
      showCount?: boolean;
      placeholder?: string;
      disabled?: boolean;
      size?: 'small' | 'default' | 'large';
      /** 下拉一次最多渲染多少个，超出给提示。 */
      limit?: number;
      /** 清空按钮；默认跟随 emptyLabel。 */
      clearable?: boolean;
    }>(),
    {
      category: '',
      emptyLabel: '',
      withStatus: false,
      bindableOnly: false,
      showCount: false,
      placeholder: '搜索编码或版本，如 PV v2',
      disabled: false,
      size: 'default',
      limit: 50,
      clearable: false,
    },
  );

  const emit = defineEmits<{ (e: 'update:modelValue', value: number): void }>();

  const keyword = ref('');

  const CategoryText: Record<string, string> = { Visual: '外观', Dimension: '尺寸', Function: '功能' };
  const categoryLabel = computed(() => CategoryText[props.category || ''] || '');

  /** 候选池：按类别过滤 + 稳定排序（编码升序、版本降序，与方案库页一致）。 */
  const pool = computed<PlanOptionLike[]>(() => {
    const list = props.category ? props.plans.filter((p) => p.category === props.category) : [...props.plans];
    return list.sort((a, b) => a.planCode.localeCompare(b.planCode) || b.version - a.version);
  });

  /** 空格分词，逐词 AND；每词在「编码 v版本 类别 状态」里做不区分大小写的包含匹配。 */
  const matched = computed<PlanOptionLike[]>(() => {
    const tokens = keyword.value.trim().toLowerCase().split(/\s+/).filter((t) => !!t);
    if (!tokens.length) return pool.value;
    return pool.value.filter((p) => {
      const hay = `${p.planCode} v${p.version} ${CategoryText[p.category || ''] || ''} ${p.statusText || ''} ${p.status || ''}`.toLowerCase();
      return tokens.every((t) => hay.includes(t));
    });
  });

  /** 当前值本身就是选项之一时，保证它一定在渲染列表里（否则模型有值但显示空白）。 */
  const current = computed(() => pool.value.find((p) => p.id === props.modelValue));

  const visible = computed<PlanOptionLike[]>(() => {
    const list = matched.value.slice(0, props.limit);
    const cur = current.value;
    if (cur && !list.some((p) => p.id === cur.id)) list.unshift(cur);
    return list;
  });

  const restCount = computed(() => Math.max(0, matched.value.length - Math.min(matched.value.length, props.limit)));
  const orphanId = computed(() => (props.modelValue > 0 && !current.value ? props.modelValue : 0));
  const empty = computed(() => matched.value.length === 0);

  function optionLabel(p: PlanOptionLike): string {
    const base = `${p.planCode} v${p.version}`;
    const statusText = p.statusText || '';
    // 置灰项必须带状态说明，否则用户不知道为什么点不动
    return statusText && (props.withStatus || !selectable(p)) ? `${base}（${statusText}）` : base;
  }

  /** 能否被选中：没开 bindableOnly 时一律可选；开了则要求 available 不为 false。 */
  function selectable(p: PlanOptionLike): boolean {
    return !props.bindableOnly || p.available !== false;
  }

  function onFilter(query: string): void {
    keyword.value = query || '';
  }

  function onVisibleChange(open: boolean): void {
    // 收起时清空关键词，避免下次打开沿用上次的过滤结果造成「明明是空的却只显示几条」
    if (!open) keyword.value = '';
  }

  function onPick(value: number | string | null | undefined): void {
    if (value === MoreToken || value === NoMatchToken) return;
    const next = typeof value === 'number' && Number.isFinite(value) ? value : 0;
    emit('update:modelValue', next);
  }
</script>

<style scoped>
  .plan-select {
    width: 100%;
  }

  .plan-select-count {
    margin-top: 2px;
    color: var(--el-text-color-secondary);
    font-size: 12px;
    line-height: 1.4;
  }
</style>
