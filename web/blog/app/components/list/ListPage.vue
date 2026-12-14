<script setup lang="ts">
// One page of a recipe list: heading, count, cards, pages. Used by all recipes, a category and a tag.
import type { ListKind } from '~~/lib/blog/pages'
import type { ListData } from '~~/lib/blog/pageData'

defineProps<{
  title: string
  kind: ListKind
  slug?: string
  list: ListData
  currentCategory?: string | null
}>()

const { t } = useI18n()
const layout = useNuxtData<{ categories: { name: string; slug: string }[] }>('layout').data
</script>

<template>
  <div class="mx-auto flex max-w-6xl flex-col gap-6 px-4 pt-6 sm:px-8 lg:pt-10">
    <header class="flex flex-col gap-1">
      <h1 class="text-3xl font-bold lg:text-4xl">{{ title }}</h1>
      <p class="text-muted">
        {{ t('list.count', list.total) }}
        <template v-if="list.pageCount > 1">
          {{ t('recipe.separator')
          }}{{ t('list.pageOf', { page: list.page, count: list.pageCount }) }}
        </template>
      </p>
    </header>
    <ListCategoryPills
      v-if="layout?.categories.length && kind !== 'tag'"
      :categories="layout.categories"
      :current="currentCategory ?? null"
      :label="t('home.categories')"
    />
    <RecipeGrid :recipes="list.cards" heading-level="h2" />
    <ListPagination :kind="kind" :slug="slug" :page="list.page" :page-count="list.pageCount" />
  </div>
</template>
