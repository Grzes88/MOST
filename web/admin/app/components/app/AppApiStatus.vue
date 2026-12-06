<script setup lang="ts">
const { t } = useI18n()
const store = useHealthStore()

onMounted(() => store.load())
</script>

<template>
  <p class="text-center text-xs text-muted">
    <span v-if="store.failed" class="text-error">{{ t('errors.network') }}</span>
    <span v-else-if="store.health">
      {{ t('health.summary', { version: store.health.version, database: store.health.database }) }}
    </span>
  </p>
</template>
