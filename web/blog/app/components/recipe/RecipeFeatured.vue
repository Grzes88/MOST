<script setup lang="ts">
// The newest recipe at the top of the home page: large photo with the "Najnowszy przepis" badge, title, summary,
// time, servings, level and "Zobacz przepis" (mock-ups 390 Glowna, desktop Main).
import type { FeaturedRecipeView } from '~~/lib/blog/view'

const props = defineProps<{ recipe: FeaturedRecipeView }>()
const { t } = useI18n()
const link = computed(() => useMostLink('blog.recipe', { slug: props.recipe.slug }))
const level = useDifficultyLabel(() => props.recipe.difficulty)
</script>

<template>
  <section
    class="grid gap-5 lg:grid-cols-2 lg:items-center lg:gap-10"
    aria-labelledby="featured-title"
  >
    <div class="relative">
      <RecipeImage
        :image="recipe.image"
        sizes="(min-width: 1024px) 560px, 100vw"
        eager
        class="aspect-[4/3] rounded-card"
      />
      <p
        class="absolute start-3 top-3 rounded-full bg-accent-soft px-3 py-1 text-xs font-semibold text-accent-ink lg:hidden"
      >
        {{ t('home.latestRecipe') }}
      </p>
    </div>
    <div class="flex flex-col gap-3 lg:gap-4">
      <p
        class="hidden self-start rounded-full bg-accent-soft px-3 py-1 text-xs font-semibold text-accent-ink lg:block"
      >
        {{ t('home.latestRecipe') }}
      </p>
      <h2 id="featured-title" class="text-3xl leading-tight font-bold lg:text-5xl">
        <NuxtLink :to="link">{{ recipe.title }}</NuxtLink>
      </h2>
      <p v-if="recipe.summary" class="text-lg text-muted">{{ recipe.summary }}</p>
      <p class="flex flex-wrap gap-x-5 gap-y-1 text-sm">
        <span v-if="recipe.totalMinutes" class="font-bold">
          {{ t('recipe.minutes', { count: recipe.totalMinutes }) }}
        </span>
        <span v-if="recipe.servings">{{ t('recipe.servings', recipe.servings) }}</span>
        <span v-if="level">
          {{ t('recipe.level') }} <strong>{{ level }}</strong>
        </span>
      </p>
      <NuxtLink
        :to="link"
        class="mt-1 flex min-h-12 items-center justify-center rounded-lg bg-brand px-6 font-semibold text-white hover:bg-brand-hover lg:self-start"
      >
        {{ t('home.seeRecipe') }}
      </NuxtLink>
    </div>
  </section>
</template>
