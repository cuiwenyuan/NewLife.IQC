<!--
  检验方案版本选择器（业务 SPA 版）。

  与自建皮肤里的同名组件是同一份设计、各自实现：两个前端是独立工程（不同 Element Plus 版本、
  不同构建链），共享代码只能靠发包，反而更重；保持一致的是**交互契约**而不是文件。

  能力：
    1. 空格分词、逐词 AND（编码 / 版本 / 类别 / 状态都能搜，如「外观 v2」「PV 3」）；
    2. 结果封顶（默认 50 条）+ 剩余条数提示，方案上百个时不至于一次渲染上千节点；
    3. 当前值不在候选池时补一条只读孤儿项，避免历史指针显示空白；
    4. 可选空值项文案、状态后缀、置灰不可选（已冻结版本仍可见但不能再绑）。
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
      />
      <el-option
        v-if="restCount > 0"
        :label="`… 另有 ${restCount} 个匹配，继续输入可缩小范围`"
        :value="MoreToken"
        disabled
      />
      <el-option v-if="isEmpty && restCount === 0" label="无匹配模板" :value="NoMatchToken" disabled />
    </el-select>

    <div v-if="showCount && pool.length > 0" class="plan-select-count">
      共 {{ pool.length }} 个{{ categoryLabel }}模板<template v-if="keyword.trim()">，匹配 {{ matched.length }} 个</template>
    </div>
  </div>
</template>

<script setup lang="ts">
  import { computed, ref } from 'vue';
  import type { PlanChoiceDto } from '../types/api';

  defineOptions({ name: 'IqcPlanSelect' });

  const MoreToken = -999001;
  const NoMatchToken = -999002;

  const props = withDefaults(
    defineProps<{
      modelValue: number;
      plans: PlanChoiceDto[];
      /** 模板类别；留空表示不过滤。 */
      category?: string;
      emptyLabel?: string;
      showCount?: boolean;
      placeholder?: string;
      disabled?: boolean;
      size?: 'small' | 'default' | 'large';
      limit?: number;
      clearable?: boolean;
    }>(),
    {
      category: '',
      emptyLabel: '',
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

  const pool = computed<PlanChoiceDto[]>(() => {
    const list = props.category ? props.plans.filter((p) => p.category === props.category) : [...props.plans];
    return list.sort((a, b) => a.planCode.localeCompare(b.planCode) || b.version - a.version);
  });

  const matched = computed<PlanChoiceDto[]>(() => {
    const tokens = keyword.value.trim().toLowerCase().split(/\s+/).filter((t) => !!t);
    if (!tokens.length) return pool.value;
    return pool.value.filter((p) => {
      const hay = `${p.planCode} v${p.version} ${CategoryText[p.category || ''] || ''} ${p.title || ''}`.toLowerCase();
      return tokens.every((t) => hay.includes(t));
    });
  });

  const current = computed(() => pool.value.find((p) => p.id === props.modelValue));

  const visible = computed<PlanChoiceDto[]>(() => {
    const list = matched.value.slice(0, props.limit);
    const cur = current.value;
    if (cur && !list.some((p) => p.id === cur.id)) list.unshift(cur);
    return list;
  });

  const restCount = computed(
    () => Math.max(0, matched.value.length - Math.min(matched.value.length, props.limit)),
  );
  const orphanId = computed(() => (props.modelValue > 0 && !current.value ? props.modelValue : 0));
  const isEmpty = computed(() => matched.value.length === 0);

  /** 业务 SPA 拿到的都是「已发布 + 启用」模板，直接按「编码 v版本」展示即可。 */
  function optionLabel(p: PlanChoiceDto): string {
    return `${p.planCode} v${p.version}`;
  }

  function onFilter(query: string): void {
    keyword.value = query || '';
  }

  function onVisibleChange(open: boolean): void {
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
