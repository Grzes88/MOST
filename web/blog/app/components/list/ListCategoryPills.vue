<script setup lang="ts">
// The category bar: real categories of the blog, scrolling sideways inside itself on a phone.
import type { CategoryLinkView } from '~~/lib/blog/view'

withDefaults(
  defineProps<{
    categories: CategoryLinkView[]
    label: string
    current?: string | null
    all?: boolean
  }>(),
  { current: null, all: true },
)
const { t } = useI18n()
const pill =
  'inline-flex min-h-11 items-center rounded-full border border-line-strong px-4 whitespace-nowrap hover:bg-soft'
</script>

<template>
  <nav :aria-label="label" class="scroll-row -mx-4 px-4 sm:mx-0 sm:px-0">
    <ul class="flex gap-2 py-1 sm:flex-wrap">
      <li v-if="all">
        <NuxtLink
          :to="useMostLink('blog.recipes')"
          :class="pill"
          active-class="border-brand bg-brand-soft font-semibold"
        >
          {{ t('home.allCategories') }}
        </NuxtLink>
      </li>
      <li v-for="category in categories" :key="category.slug">
        <NuxtLink
          :to="useMostLink('blog.category', { slug: category.slug })"
          :class="[pill, category.slug === current && 'border-brand bg-brand-soft font-semibold']"
          :aria-current="category.slug === current ? 'page' : undefined"
        >
          {{ category.name }}
        </NuxtLink>
      </li>
    </ul>
  </nav>
</template>
