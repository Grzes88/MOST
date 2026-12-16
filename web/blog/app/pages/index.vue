<script setup lang="ts">
// Home (mock-ups 390 Glowna, desktop Main without the elements outside the MVP).
import { jsonLdText, websiteJsonLd } from '~~/lib/blog/jsonld'

definePageMeta({ name: 'blog.home' })

const { t } = useI18n()
const layout = await useBlogPage('layout', (blog) => blog.layout())
const home = await useBlogPage('home', (blog) => blog.home())
const site = computed(() => layout.value.site)

useBlogSeo({
  title: () => site.value.tagline ?? '',
  description: () => site.value.tagline,
  path: useMostLink('blog.home'),
  image: () => home.value.featured?.image?.src ?? null,
})
useHead({
  script: [
    {
      type: 'application/ld+json',
      innerHTML: () => jsonLdText(websiteJsonLd(site.value.name, site.value.origin)),
    },
  ],
})
</script>

<template>
  <div class="mx-auto flex max-w-6xl flex-col gap-8 px-4 pt-4 sm:px-8 lg:gap-12 lg:pt-10">
    <h1 class="sr-only">{{ site.name }}</h1>
    <RecipeFeatured v-if="home.featured" :recipe="home.featured" />
    <p v-else class="py-16 text-center text-lg text-muted">{{ t('home.empty') }}</p>

    <ListCategoryPills
      v-if="layout.categories.length"
      :categories="layout.categories"
      :label="t('home.categories')"
    />

    <section v-if="home.latest.length" aria-labelledby="latest-title" class="flex flex-col gap-4">
      <div class="flex items-baseline justify-between gap-4">
        <h2 id="latest-title" class="text-2xl font-bold lg:text-3xl">{{ t('home.latest') }}</h2>
        <NuxtLink
          :to="useMostLink('blog.recipes')"
          class="hidden font-semibold text-brand underline underline-offset-4 lg:inline"
        >
          {{ t('home.allRecipesLink') }}
        </NuxtLink>
      </div>
      <RecipeGrid :recipes="home.latest" />
      <NuxtLink
        :to="useMostLink('blog.recipes')"
        class="mt-2 flex min-h-12 items-center justify-center rounded-lg border border-line-strong bg-soft font-semibold text-brand lg:hidden"
      >
        {{ t('home.allRecipes') }}
      </NuxtLink>
    </section>

    <section class="rounded-card bg-soft p-6 lg:p-8" aria-labelledby="cook-promo-title">
      <h2 id="cook-promo-title" class="text-2xl font-bold">{{ t('home.cookPromo.title') }}</h2>
      <p class="mt-2 text-muted">{{ t('home.cookPromo.text') }}</p>
    </section>
  </div>
</template>
