<script setup lang="ts">
// Overview card (most.overview): a widget loads its own data, like the shell components (docs/frontend.md).
const { t, d, n } = useI18n()
const api = useApi()
const workspace = useWorkspaceStore()
const workspaceId = computed(() => workspace.current?.workspaceId ?? '')

const { data, status } = await useAsyncData(
  () => `recipe-overview-${workspaceId.value}`,
  async () => {
    const id = workspaceId.value
    const [all, drafts, scheduled] = await Promise.all([
      api.recipes.list(id, { pageSize: 1 }),
      api.recipes.list(id, { status: 'Draft', pageSize: 1 }),
      api.recipes.list(id, { status: 'Scheduled', sort: 'publishedAt', pageSize: 1 }),
    ])
    return {
      total: all.totalCount,
      drafts: drafts.totalCount,
      next: scheduled.items[0] ?? null,
    }
  },
)
const workspaceSlug = computed(() => workspace.current?.workspaceSlug ?? '')
const recipesPath = computed(() =>
  useMostLink('content.recipes', { workspace: workspaceSlug.value }),
)
</script>

<template>
  <UCard :ui="{ header: 'flex items-center gap-2 text-[17px]' }">
    <template #header>
      <UIcon name="i-lucide-chef-hat" class="size-5 text-primary" />
      <span class="me-auto">{{ t('recipes.overview.title') }}</span>
      <UButton
        :to="recipesPath"
        variant="link"
        size="sm"
        class="max-md:min-h-11"
        trailing-icon="i-lucide-arrow-right"
        :label="t('recipes.overview.open')"
      />
    </template>

    <USkeleton v-if="status === 'pending'" class="h-20" />
    <p v-else-if="status === 'error' || !data" class="text-sm text-muted">
      {{ t('recipes.overview.loadFailed') }}
    </p>
    <div v-else class="flex flex-col gap-4">
      <dl class="grid grid-cols-2 gap-3">
        <div class="rounded-md bg-pill p-3">
          <dt class="text-xs text-muted">{{ t('recipes.overview.total') }}</dt>
          <dd class="font-display text-2xl font-bold text-highlighted">
            {{ n(data.total, 'integer') }}
          </dd>
        </div>
        <div class="rounded-md bg-pill p-3">
          <dt class="text-xs text-muted">{{ t('recipes.overview.drafts') }}</dt>
          <dd class="font-display text-2xl font-bold text-highlighted">
            {{ n(data.drafts, 'integer') }}
          </dd>
        </div>
      </dl>
      <div class="text-sm">
        <p class="text-xs text-muted">{{ t('recipes.overview.nextScheduled') }}</p>
        <NuxtLink
          v-if="data.next"
          :to="useMostLink('content.recipe', { workspace: workspaceSlug, recipe: data.next.slug })"
          class="font-medium text-highlighted hover:underline"
        >
          {{ data.next.title }}
        </NuxtLink>
        <span v-if="data.next?.publishedAt" class="ms-1 text-muted">
          {{ t('recipes.overview.at', { date: d(new Date(data.next.publishedAt), 'dateTime') }) }}
        </span>
        <p v-if="!data.next" class="text-muted">{{ t('recipes.overview.noneScheduled') }}</p>
      </div>
    </div>
  </UCard>
</template>
