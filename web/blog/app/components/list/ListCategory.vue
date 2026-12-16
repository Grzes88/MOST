<script setup lang="ts">
// The recipes of a category, page `page` (`/kategorie/zupy`, `/kategorie/zupy/2`).
import { breadcrumbJsonLd, jsonLdText } from '~~/lib/blog/jsonld'
import { listPagePath } from '~~/lib/blog/pages'

const props = defineProps<{ slug: string; page: number }>()
const { t } = useI18n()
const layout = await useBlogPage('layout', (blog) => blog.layout())
const list = await useBlogPage(`category:${props.slug}:${props.page}`, (blog) =>
  blog.category(props.slug, props.page),
)
const name = list.value.category.name

useBlogSeo({
  title: props.page > 1 ? t('list.pageTitle', { title: name, page: props.page }) : name,
  description: t('list.categoryDescription', { name }),
  path: listPagePath('category', props.page, props.slug),
})
useHead({
  script: [
    {
      type: 'application/ld+json',
      innerHTML: jsonLdText(
        breadcrumbJsonLd(
          [
            { name: t('list.recipesTitle'), path: useMostLink('blog.recipes') },
            { name, path: useMostLink('blog.category', { slug: props.slug }) },
          ],
          layout.value.site.origin,
        ),
      ),
    },
  ],
})
</script>

<template>
  <ListPage :title="name" kind="category" :slug="slug" :list="list" :current-category="slug" />
</template>
