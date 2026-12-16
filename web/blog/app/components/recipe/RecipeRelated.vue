<script setup lang="ts">
// "Może też Ci zasmakować": recipes from the same category (Delivery API related). A list with thumbnails on a
// phone, cards from sm up.
import type { RecipeCardView } from '~~/lib/blog/view'

defineProps<{ recipes: RecipeCardView[] }>()
const { t } = useI18n()
</script>

<template>
  <section aria-labelledby="related-title" class="print-hide">
    <h2 id="related-title" class="text-2xl font-bold lg:text-3xl">{{ t('recipe.related') }}</h2>
    <ul
      class="mt-4 flex flex-col gap-3 sm:grid sm:grid-cols-[repeat(auto-fill,minmax(min(240px,100%),1fr))] sm:gap-6"
    >
      <li
        v-for="recipe in recipes"
        :key="recipe.slug"
        class="group relative flex min-w-0 gap-3 sm:flex-col"
      >
        <RecipeImage
          :image="recipe.image"
          sizes="(min-width: 640px) 300px, 112px"
          class="aspect-[4/3] w-28 shrink-0 rounded-lg sm:w-full sm:rounded-card"
        />
        <div class="flex min-w-0 flex-col justify-center gap-1">
          <h3 class="leading-snug font-bold">
            <NuxtLink
              :to="useMostLink('blog.recipe', { slug: recipe.slug })"
              class="after:absolute after:inset-0 group-hover:underline"
            >
              {{ recipe.title }}
            </NuxtLink>
          </h3>
          <RecipeMeta :total-minutes="recipe.totalMinutes" :servings="recipe.servings" />
        </div>
      </li>
    </ul>
  </section>
</template>
