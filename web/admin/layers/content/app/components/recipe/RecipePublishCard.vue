<script setup lang="ts">
import type { ContentPublicationState } from '~/utils/api/types'

// Status and publication date. The date is local (browser time zone); the page sends it in UTC.
const publishAt = defineModel<string>('publishAt', { required: true })
const props = defineProps<{
  status: ContentPublicationState
  publishedAt: string | null
  canPublish: boolean
  canDelete: boolean
  busy?: boolean
}>()
const emit = defineEmits<{ publish: []; unpublish: []; remove: [] }>()

const { t, d } = useI18n()
const schedules = computed(() => isFutureLocalDateTime(publishAt.value))
const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone

/** A scheduled recipe goes live now: without a date the page publishes immediately. */
function publishNow(): void {
  publishAt.value = ''
  emit('publish')
}
</script>

<template>
  <UCard :ui="{ header: 'text-[17px]' }">
    <template #header>{{ t('recipes.publish.title') }}</template>
    <div class="flex flex-col gap-4">
      <div class="flex flex-col gap-1.5">
        <span class="text-sm font-medium text-highlighted">{{ t('recipes.publish.status') }}</span>
        <div>
          <RecipeStatusBadge :status="status" :published-at="publishedAt" />
        </div>
        <p v-if="status === 'Published' && publishedAt" class="text-sm text-muted">
          {{ t('recipes.publish.publishedOn', { date: d(new Date(publishedAt), 'dateTime') }) }}
        </p>
      </div>

      <template v-if="canPublish && status !== 'Published'">
        <UFormField
          :label="t('recipes.publish.date')"
          name="publishAt"
          :help="t('recipes.publish.dateHelp', { zone: timeZone })"
        >
          <UInput v-model="publishAt" type="datetime-local" class="w-full" />
        </UFormField>
        <div class="flex flex-wrap gap-2">
          <UButton
            v-if="status === 'Scheduled'"
            color="neutral"
            variant="outline"
            :disabled="busy || !schedules"
            :label="t('recipes.publish.reschedule')"
            @click="emit('publish')"
          />
          <UButton
            v-if="status === 'Scheduled'"
            color="neutral"
            variant="outline"
            :disabled="busy"
            :label="t('recipes.publish.publishNow')"
            @click="publishNow"
          />
        </div>
      </template>
      <p v-else-if="!canPublish && props.status === 'Draft'" class="text-sm text-muted">
        {{ t('recipes.publish.noPermission') }}
      </p>

      <UButton
        v-if="canDelete && status === 'Draft'"
        color="error"
        variant="ghost"
        icon="i-lucide-trash-2"
        class="self-start"
        :disabled="busy"
        :label="t('recipes.publish.delete')"
        @click="emit('remove')"
      />
    </div>
  </UCard>
</template>
