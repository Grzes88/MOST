<script setup lang="ts">
import type { TableColumn } from '@nuxt/ui'
import type { RecipeListItem } from '~/utils/api/types'

defineProps<{
  recipes: RecipeListItem[]
  /** Slug of the workspace (its address). */
  workspace: string
  loading?: boolean
}>()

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
  <div>
    <!-- From md: the table. -->
    <UTable
      data-testid="recipe-table"
      class="hidden md:block"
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
          :to="useMostLink('content.recipe', { workspace, recipe: row.original.slug })"
          class="font-semibold text-highlighted hover:underline"
        >
          {{ row.original.title }}
        </NuxtLink>
        <p class="text-[13px] text-muted">
          {{ t('recipes.slugPath', { slug: row.original.slug }) }}
        </p>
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

    <!-- Below md: one card per recipe (the whole card opens it), no horizontal scrolling. -->
    <div data-testid="recipe-cards" class="md:hidden">
      <div v-if="loading && recipes.length === 0" class="flex flex-col gap-3 p-4">
        <USkeleton v-for="i in 3" :key="i" class="h-20 rounded-md" />
      </div>
      <ul v-else class="divide-y divide-default">
        <li v-for="recipe in recipes" :key="recipe.id" data-testid="recipe-card">
          <NuxtLink
            :to="useMostLink('content.recipe', { workspace, recipe: recipe.slug })"
            class="flex items-start gap-3 p-4 active:bg-elevated/50"
          >
            <img
              v-if="recipe.thumbnail"
              :src="recipe.thumbnail.url"
              alt=""
              loading="lazy"
              class="h-14 w-16 shrink-0 rounded-md object-cover"
            />
            <div
              v-else
              class="flex h-14 w-16 shrink-0 items-center justify-center rounded-md bg-pill"
            >
              <UIcon name="i-lucide-image" class="size-5 text-dimmed" />
            </div>
            <div class="flex min-w-0 flex-1 flex-col gap-1">
              <span class="line-clamp-2 font-semibold break-words text-highlighted">
                {{ recipe.title }}
              </span>
              <div class="flex flex-wrap items-center gap-x-2 gap-y-1 text-[13px] text-muted">
                <RecipeStatusBadge :status="recipe.status" :published-at="recipe.publishedAt" />
                <span :class="recipe.categoryName ? '' : 'text-dimmed'">
                  {{ recipe.categoryName ?? t('recipes.list.noCategory') }}
                </span>
              </div>
              <span class="text-[13px] text-muted">
                {{
                  t('recipes.list.updatedOn', { date: d(new Date(recipe.updatedAt), 'dateTime') })
                }}
              </span>
            </div>
            <UIcon name="i-lucide-chevron-right" class="mt-1 size-5 shrink-0 text-dimmed" />
          </NuxtLink>
        </li>
      </ul>
    </div>
  </div>
</template>
