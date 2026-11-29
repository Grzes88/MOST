<script setup lang="ts">
import { RouterView } from 'vue-router'
import { useI18n } from 'vue-i18n'
import LanguageSwitcher from '@/components/LanguageSwitcher.vue'

const { t } = useI18n()
</script>

<template>
  <header class="top-bar">
    <strong>{{ t('app.title') }}</strong>
    <LanguageSwitcher />
  </header>
  <RouterView />
</template>

<style scoped>
.top-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding-block: 0.75rem;
  padding-inline: 1rem;
  border-block-end: 1px solid #ddd;
  font-family: system-ui, sans-serif;
}
</style>
