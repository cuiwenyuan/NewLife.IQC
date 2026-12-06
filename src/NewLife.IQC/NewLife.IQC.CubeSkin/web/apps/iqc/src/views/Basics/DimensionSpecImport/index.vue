<!-- 深链直达：菜单尚未加载时由 customView 走本文件，与菜单入口共用同一个页面组件 -->
<template>
  <Page />
</template>

<script setup lang="ts">
  import Page from './DefaultListPage.vue';

  defineOptions({ name: 'IqcDimensionSpecImportIndex' });
</script>
