<script setup lang="ts">
// The recipes with a tag, page `page` (`/tagi/na-zakwasie`, `/tagi/na-zakwasie/2`).
import { listPagePath } from '~~/lib/blog/pages'

const props = defineProps<{ slug: string; page: number }>()
const { t } = useI18n()
const list = await useBlogPage(`tag:${props.slug}:${props.page}`, (blog) =>
  blog.tag(props.slug, props.page),
)
const title = t('list.tagTitle', { name: list.value.tag.name })

useBlogSeo({
  title: props.page > 1 ? t('list.pageTitle', { title, page: props.page }) : title,
  description: t('list.tagDescription', { name: list.value.tag.name }),
  path: listPagePath('tag', props.page, props.slug),
})
</script>

<template>
  <ListPage :title="title" kind="tag" :slug="slug" :list="list" />
</template>
