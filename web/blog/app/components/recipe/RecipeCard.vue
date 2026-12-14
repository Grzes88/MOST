<script setup lang="ts">
// A recipe in a grid (home, lists): photo, category, title, time and servings; the whole card is the link.
import type { RecipeCardView } from '~~/lib/blog/view'

withDefaults(defineProps<{ recipe: RecipeCardView; headingLevel?: 'h2' | 'h3' }>(), {
  headingLevel: 'h3',
})
</script>

<template>
  <article class="group relative flex min-w-0 flex-col gap-1.5">
    <RecipeImage
      :image="recipe.image"
      sizes="(min-width: 1024px) 360px, (min-width: 640px) 45vw, 46vw"
      class="mb-1.5 aspect-[4/3] rounded-card"
    />
    <p v-if="recipe.category" class="text-xs font-bold tracking-wide text-accent uppercase">
      {{ recipe.category.name }}
    </p>
    <component :is="headingLevel" class="text-base leading-snug font-bold sm:text-lg">
      <NuxtLink
        :to="useMostLink('blog.recipe', { slug: recipe.slug })"
        class="after:absolute after:inset-0 group-hover:underline"
      >
        {{ recipe.title }}
      </NuxtLink>
    </component>
    <RecipeMeta :total-minutes="recipe.totalMinutes" :servings="recipe.servings" />
  </article>
</template>
