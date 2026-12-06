<script setup lang="ts">
import type { ContentPublicationState } from '~/utils/api/types'

const props = defineProps<{ status: ContentPublicationState; publishedAt?: string | null }>()

const { t, d } = useI18n()

/** Draft grey, scheduled amber with its date, published green (spec 005). */
const badge = computed(() => {
  switch (props.status) {
    case 'Scheduled':
      return {
        color: 'warning' as const,
        icon: 'i-lucide-clock',
        label: props.publishedAt
          ? t('recipes.status.scheduledAt', { date: d(new Date(props.publishedAt), 'dateTime') })
          : t('recipes.status.scheduled'),
      }
    case 'Published':
      return {
        color: 'success' as const,
        icon: 'i-lucide-circle-check',
        label: t('recipes.status.published'),
      }
    default:
      return {
        color: 'neutral' as const,
        icon: 'i-lucide-pencil-line',
        label: t('recipes.status.draft'),
      }
  }
})
</script>

<template>
  <UBadge
    :color="badge.color"
    variant="soft"
    :icon="badge.icon"
    class="rounded-full px-2.5 py-1 whitespace-nowrap"
    :label="badge.label"
  />
</template>
