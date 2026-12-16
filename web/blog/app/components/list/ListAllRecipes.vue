<script setup lang="ts">
// All recipes, page `page` (`/przepisy`, `/przepisy/strona/2`).
import { listPagePath } from '~~/lib/blog/pages'

const props = defineProps<{ page: number }>()
const { t } = useI18n()
const layout = await useBlogPage('layout', (blog) => blog.layout())
const list = await useBlogPage(`recipes:${props.page}`, (blog) => blog.recipes(props.page))
const title = t('list.recipesTitle')

useBlogSeo({
  title: props.page > 1 ? t('list.pageTitle', { title, page: props.page }) : title,
  description: t('list.recipesDescription', { name: layout.value.site.name }),
  path: listPagePath('recipes', props.page),
})
</script>

<template>
  <ListPage :title="title" kind="recipes" :list="list" />
</template>
