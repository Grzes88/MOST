<script setup lang="ts">
// Visible publication and update dates (<time datetime>); the update only when it is another day.
const props = defineProps<{ publishedAt: string; updatedAt: string }>()
const { t, d } = useI18n()
const day = (value: string) => d(new Date(value), 'date')
const updatedLater = computed(
  () => props.updatedAt > props.publishedAt && day(props.updatedAt) !== day(props.publishedAt),
)
</script>

<template>
  <p class="text-sm text-muted">
    {{ t('recipe.published') }}
    <time :datetime="publishedAt">{{ day(publishedAt) }}</time>
    <template v-if="updatedLater">
      <span aria-hidden="true">{{ t('recipe.separator') }}</span>
      {{ t('recipe.updated') }}
      <time :datetime="updatedAt">{{ day(updatedAt) }}</time>
    </template>
  </p>
</template>
