<script setup lang="ts">
// A recipe (mock-ups 390 Przepis, desktop Recipe without the elements outside the MVP). The whole recipe is in the
// generated HTML; JavaScript only adds the servings, sharing and the cooking mode (#gotowanie, opened on demand).
import { breadcrumbJsonLd, jsonLdText, recipeJsonLd } from '~~/lib/blog/jsonld'

definePageMeta({ name: 'blog.recipe' })

const COOK_HASH = '#gotowanie'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const slug = String(route.params.slug)
const layout = await useBlogPage('layout', (blog) => blog.layout())
const data = await useBlogPage(`recipe:${slug}`, (blog) => blog.recipe(slug))
const recipe = computed(() => data.value.recipe)
const site = computed(() => layout.value.site)
const path = useMostLink('blog.recipe', { slug })
const url = computed(() => (site.value.origin ? new URL(path, site.value.origin).href : null))

const crumbs = computed(() => [
  { name: t('list.recipesTitle'), path: useMostLink('blog.recipes') },
  ...(recipe.value.category
    ? [
        {
          name: recipe.value.category.name,
          path: useMostLink('blog.category', { slug: recipe.value.category.slug }),
        },
      ]
    : []),
  { name: recipe.value.title, path },
])

const state = useRecipeState(slug, recipe.value.servings, recipe.value.steps.length)

// The cooking mode lives in this page (no page of its own): the address gets #gotowanie, so "back" closes it and a
// reload reopens it.
const cooking = ref(false)
onMounted(() => {
  cooking.value = route.hash === COOK_HASH
})
watch(
  () => route.hash,
  (hash) => {
    cooking.value = hash === COOK_HASH
  },
)

function openCooking(): void {
  void router.push({ hash: COOK_HASH })
}

function closeCooking(): void {
  if (window.history.state?.back) router.back()
  else void router.replace({ hash: '' })
}

useBlogSeo({
  title: () => recipe.value.seoTitle,
  description: () => recipe.value.seoDescription,
  path,
  image: () => recipe.value.imageUrls[0] ?? null,
  type: 'article',
})
useHead({
  script: [
    {
      type: 'application/ld+json',
      innerHTML: () =>
        jsonLdText(
          recipeJsonLd(recipe.value, { origin: site.value.origin, blogName: site.value.name }),
        ),
    },
    {
      type: 'application/ld+json',
      innerHTML: () => jsonLdText(breadcrumbJsonLd(crumbs.value, site.value.origin)),
    },
  ],
})
</script>

<template>
  <article class="mx-auto flex max-w-6xl flex-col gap-6 pt-4 sm:px-8 lg:gap-8 lg:pt-8">
    <header class="flex flex-col gap-6 lg:gap-6">
      <div class="flex flex-col gap-2 px-4 sm:px-0">
        <RecipeBreadcrumbs :crumbs="crumbs" class="print-hide" />
        <h1 class="text-3xl leading-tight font-bold lg:text-5xl">{{ recipe.title }}</h1>
        <p v-if="recipe.summary" class="text-lg text-muted">{{ recipe.summary }}</p>
        <RecipeDates :published-at="recipe.publishedAt" :updated-at="recipe.updatedAt" />
      </div>
      <RecipeImage
        :image="recipe.image"
        sizes="(min-width: 1152px) 1088px, (min-width: 640px) calc(100vw - 4rem), 100vw"
        eager
        class="print-hide aspect-[4/3] sm:rounded-card lg:order-last lg:aspect-[16/7]"
      />
      <div
        class="flex flex-col gap-3 px-4 sm:px-0 lg:flex-row lg:items-start lg:justify-between lg:gap-6"
      >
        <RecipeFacts :recipe="recipe" />
        <RecipeActions :title="recipe.title" :url="url" @cook="openCooking" />
      </div>
    </header>

    <div
      class="grid gap-8 px-4 sm:px-0 lg:grid-cols-[minmax(0,20rem)_minmax(0,1fr)] lg:items-start lg:gap-10"
    >
      <RecipeIngredients
        v-model:servings="state.servings.value"
        :groups="recipe.ingredientGroups"
        :base="recipe.servings"
        class="lg:sticky lg:top-6"
      />
      <div class="flex min-w-0 flex-col gap-8">
        <RecipeSteps :steps="recipe.steps" />
        <aside v-if="recipe.tip" class="rounded-card bg-soft p-5" aria-labelledby="tip-title">
          <h2 id="tip-title" class="font-bold">{{ t('recipe.tip') }}</h2>
          <p class="mt-1 text-muted">{{ recipe.tip }}</p>
        </aside>
        <nav v-if="recipe.tags.length" :aria-label="t('recipe.tags')" class="print-hide">
          <ul class="flex flex-wrap gap-2">
            <li v-for="tag in recipe.tags" :key="tag.slug">
              <NuxtLink
                :to="useMostLink('blog.tag', { slug: tag.slug })"
                class="inline-flex min-h-11 items-center rounded-full border border-line-strong px-4 text-sm hover:bg-soft"
              >
                {{ t('list.tagTitle', { name: tag.name }) }}
              </NuxtLink>
            </li>
          </ul>
        </nav>
      </div>
    </div>

    <RecipeRelated v-if="data.related.length" :recipes="data.related" class="px-4 sm:px-0" />

    <LazyCookMode
      v-if="cooking"
      v-model:servings="state.servings.value"
      v-model:step="state.step.value"
      v-model:timers="state.timers.value"
      :recipe="recipe"
      :url="url"
      @close="closeCooking"
    />
  </article>
</template>
