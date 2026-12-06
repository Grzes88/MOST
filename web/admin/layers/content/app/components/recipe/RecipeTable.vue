<script setup lang="ts">
import type { TableColumn } from '@nuxt/ui'
import type { RecipeListItem } from '~/utils/api/types'

defineProps<{ recipes: RecipeListItem[]; workspaceId: string; loading?: boolean }>()

const { t, d } = useI18n()

const columns = computed<TableColumn<RecipeListItem>[]>(() => [
  { id: 'thumbnail', header: '' },
  { accessorKey: 'title', header: t('recipes.list.recipe') },
  { accessorKey: 'categoryName', header: t('recipes.list.category') },
  { accessorKey: 'status', header: t('recipes.list.status') },
  { accessorKey: 'updatedAt', header: t('recipes.list.updatedAt') },
])
</script>

<template>
  <UTable
    :data="recipes"
    :columns="columns"
    :loading="loading"
    :ui="{ th: 'font-medium text-muted', td: 'py-3' }"
  >
    <template #thumbnail-cell="{ row }">
      <img
        v-if="row.original.thumbnail"
        :src="row.original.thumbnail.url"
        alt=""
        loading="lazy"
        class="h-12 w-16 rounded-md object-cover"
      />
      <div v-else class="flex h-12 w-16 items-center justify-center rounded-md bg-pill">
        <UIcon name="i-lucide-image" class="size-5 text-dimmed" />
      </div>
    </template>
    <template #title-cell="{ row }">
      <NuxtLink
        :to="`/w/${workspaceId}/recipes/${row.original.id}`"
        class="font-semibold text-highlighted hover:underline"
      >
        {{ row.original.title }}
      </NuxtLink>
      <p class="text-[13px] text-muted">{{ t('recipes.slugPath', { slug: row.original.slug }) }}</p>
    </template>
    <template #categoryName-cell="{ row }">
      <span :class="row.original.categoryName ? '' : 'text-dimmed'">
        {{ row.original.categoryName ?? t('recipes.list.noCategory') }}
      </span>
    </template>
    <template #status-cell="{ row }">
      <RecipeStatusBadge :status="row.original.status" :published-at="row.original.publishedAt" />
    </template>
    <template #updatedAt-cell="{ row }">
      {{ d(new Date(row.original.updatedAt), 'dateTime') }}
    </template>
  </UTable>
</template>
