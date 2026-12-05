<script setup lang="ts">
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { useSessionStore } from '@/stores/session'

const { t } = useI18n()
const { me } = storeToRefs(useSessionStore())
</script>

<template>
  <main class="page">
    <h1>{{ t('start.greeting', { name: me?.displayName ?? '' }) }}</h1>
    <p>{{ t('start.noWorkspaces') }}</p>
  </main>
</template>

<style scoped>
.page {
  padding-block: 1.5rem;
  padding-inline: 1.5rem;
}
</style>
