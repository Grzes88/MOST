<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import { useI18n } from 'vue-i18n'

const props = defineProps<{ kind: 'forbidden' | 'notFound' }>()
const { t } = useI18n()

const text = computed(() =>
  props.kind === 'forbidden' ? t('errors.forbidden') : t('errors.notFound'),
)
</script>

<template>
  <main class="page">
    <h1>{{ text }}</h1>
    <RouterLink to="/">{{ t('common.backToStart') }}</RouterLink>
  </main>
</template>

<style scoped>
.page {
  padding-block: 1.5rem;
  padding-inline: 1.5rem;
}
</style>
