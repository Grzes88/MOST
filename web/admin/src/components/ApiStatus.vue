<script setup lang="ts">
import { onMounted } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { useHealthStore } from '@/stores/health'

const { t } = useI18n()
const store = useHealthStore()
const { health, failed } = storeToRefs(store)

onMounted(() => store.load())
</script>

<template>
  <p class="api-status">
    <span v-if="failed" class="api-status__error">{{ t('errors.network') }}</span>
    <span v-else-if="health">
      {{ t('health.summary', { version: health.version, database: health.database }) }}
    </span>
  </p>
</template>

<style scoped>
.api-status {
  margin-block-start: 2rem;
  font-size: 0.8rem;
  color: #666;
  text-align: center;
}

.api-status__error {
  color: #b00020;
}
</style>
