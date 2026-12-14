<script setup lang="ts">
// Pages of a list (all recipes, a category, a tag): 24 recipes a page, each page its own address.
import { listPagePath, type ListKind } from '~~/lib/blog/pages'

const props = defineProps<{ kind: ListKind; slug?: string; page: number; pageCount: number }>()
const { t } = useI18n()
const href = (page: number) => listPagePath(props.kind, page, props.slug)
const pages = computed(() => Array.from({ length: props.pageCount }, (_, index) => index + 1))
const item = 'grid min-h-11 min-w-11 place-items-center rounded-lg border border-line-strong px-3'
</script>

<template>
  <nav v-if="pageCount > 1" :aria-label="t('list.pagination')" class="flex justify-center">
    <ul class="flex flex-wrap items-center justify-center gap-2">
      <li v-if="page > 1">
        <NuxtLink :to="href(page - 1)" :class="item" rel="prev">{{ t('list.previous') }}</NuxtLink>
      </li>
      <li v-for="number in pages" :key="number">
        <NuxtLink
          :to="href(number)"
          :class="[item, number === page && 'border-brand bg-brand text-white']"
          :aria-current="number === page ? 'page' : undefined"
          :aria-label="t('list.page', { page: number })"
        >
          {{ number }}
        </NuxtLink>
      </li>
      <li v-if="page < pageCount">
        <NuxtLink :to="href(page + 1)" :class="item" rel="next">{{ t('list.next') }}</NuxtLink>
      </li>
    </ul>
  </nav>
</template>
