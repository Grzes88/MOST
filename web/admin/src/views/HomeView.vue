<script setup lang="ts">
import { onMounted, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { useHealthStore } from '@/stores/health'

const { t, d, locale } = useI18n()
const store = useHealthStore()
const { health, loading, failed, errorReason, checkedAt, checks } = storeToRefs(store)

onMounted(() => store.load())

// API texts come in the requested language, so ask again after switching.
watch(locale, () => store.load())
</script>

<template>
  <main class="home">
    <h1>{{ t('app.title') }}</h1>

    <p v-if="loading">{{ t('health.checking') }}</p>
    <p v-else-if="failed" class="error">{{ errorReason ?? t('errors.network') }}</p>
    <dl v-else-if="health">
      <dt>{{ t('health.application') }}</dt>
      <dd>{{ health.name }}</dd>
      <dt>{{ t('health.version') }}</dt>
      <dd>{{ health.version }}</dd>
      <dt>{{ t('health.database') }}</dt>
      <dd>{{ health.database }}</dd>
    </dl>

    <p v-if="checkedAt" class="meta">
      <span>{{ t('health.checkedAt', { time: d(checkedAt, 'time') }) }}</span>
      <span>{{ t('health.checks', { count: checks }, checks) }}</span>
    </p>

    <button type="button" :disabled="loading" @click="store.load()">
      {{ t('health.refresh') }}
    </button>
  </main>
</template>

<style scoped>
.home {
  font-family: system-ui, sans-serif;
  max-inline-size: 32rem;
  margin-block: 4rem;
  margin-inline: auto;
  padding-inline: 1rem;
  text-align: start;
}

dl {
  display: grid;
  grid-template-columns: max-content 1fr;
  gap: 0.25rem 1rem;
}

dt {
  font-weight: 600;
}

dd {
  margin: 0;
}

.meta {
  display: flex;
  gap: 1rem;
  color: #555;
}

.error {
  color: #b00020;
}
</style>
