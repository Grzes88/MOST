<script setup lang="ts">
// Three tiles at the top of a recipe: total time, servings, level (decision for 006c); the prep and cook times
// below them.
import type { RecipeView } from '~~/lib/blog/view'

const props = defineProps<{ recipe: RecipeView }>()
const { t } = useI18n()
const level = useDifficultyLabel(() => props.recipe.difficulty)
const tile = 'flex min-w-0 flex-col rounded-lg border border-line px-3 py-2'
</script>

<template>
  <div class="flex flex-col gap-2">
    <dl class="grid grid-cols-3 gap-2 lg:flex lg:gap-3">
      <div v-if="recipe.totalMinutes" :class="tile">
        <dt class="text-xs text-muted">{{ t('recipe.time') }}</dt>
        <dd class="font-bold">{{ t('recipe.minutes', { count: recipe.totalMinutes }) }}</dd>
      </div>
      <div v-if="recipe.servings" :class="tile">
        <dt class="text-xs text-muted">{{ t('recipe.yield') }}</dt>
        <dd class="font-bold">{{ t('recipe.servings', recipe.servings) }}</dd>
      </div>
      <div v-if="level" :class="tile">
        <dt class="text-xs text-muted">{{ t('recipe.level') }}</dt>
        <dd class="font-bold">{{ level }}</dd>
      </div>
    </dl>
    <p v-if="recipe.prepMinutes || recipe.cookMinutes" class="text-sm text-muted">
      <span v-if="recipe.prepMinutes">
        {{ t('recipe.prep') }}
        <strong class="text-ink">{{ t('recipe.minutes', { count: recipe.prepMinutes }) }}</strong>
      </span>
      <span v-if="recipe.prepMinutes && recipe.cookMinutes" aria-hidden="true">{{
        t('recipe.separator')
      }}</span>
      <span v-if="recipe.cookMinutes">
        {{ t('recipe.cook') }}
        <strong class="text-ink">{{ t('recipe.minutes', { count: recipe.cookMinutes }) }}</strong>
      </span>
    </p>
  </div>
</template>
