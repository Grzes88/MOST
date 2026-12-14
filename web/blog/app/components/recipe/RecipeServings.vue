<script setup lang="ts">
// − N porcje + : the servings the quantities are shown for (1–12, more when the recipe itself is for more).
import { MIN_SERVINGS, maxServings } from '~~/lib/blog/quantity'

const props = withDefaults(defineProps<{ base: number | null; dark?: boolean }>(), { dark: false })
const servings = defineModel<number>({ required: true })
const { t } = useI18n()
const max = computed(() => maxServings(props.base))
const button = computed(() =>
  props.dark
    ? 'grid size-11 cursor-pointer place-items-center rounded-lg text-cook-text hover:bg-cook-raised disabled:cursor-default disabled:opacity-40'
    : 'grid size-11 cursor-pointer place-items-center rounded-lg border border-line-strong hover:bg-soft disabled:cursor-default disabled:opacity-40',
)
</script>

<template>
  <div class="flex items-center gap-1">
    <button
      type="button"
      :class="button"
      :disabled="servings <= MIN_SERVINGS"
      :aria-label="t('recipe.fewerServings')"
      @click="servings = Math.max(MIN_SERVINGS, servings - 1)"
    >
      <BlogIcon name="minus" class="size-4" />
    </button>
    <output class="min-w-20 text-center text-sm font-semibold tabular-nums" aria-live="polite">
      {{ t('recipe.servings', servings) }}
    </output>
    <button
      type="button"
      :class="button"
      :disabled="servings >= max"
      :aria-label="t('recipe.moreServings')"
      @click="servings = Math.min(max, servings + 1)"
    >
      <BlogIcon name="plus" class="size-4" />
    </button>
  </div>
</template>
