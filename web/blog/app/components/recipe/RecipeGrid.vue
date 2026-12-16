<script setup lang="ts">
// Recipe cards: 2 columns on a phone, auto-fill of at least 300 px from sm up (spec 006c, "Główna").
import type { RecipeCardView } from '~~/lib/blog/view'

defineProps<{ recipes: RecipeCardView[]; headingLevel?: 'h2' | 'h3' }>()
</script>

<template>
  <ul
    class="grid grid-cols-2 gap-x-3 gap-y-6 sm:grid-cols-[repeat(auto-fill,minmax(min(300px,100%),1fr))] sm:gap-x-6 sm:gap-y-8"
  >
    <li v-for="recipe in recipes" :key="recipe.slug" class="min-w-0">
      <RecipeCard :recipe="recipe" :heading-level="headingLevel" />
    </li>
  </ul>
</template>
