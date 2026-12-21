<script setup lang="ts">
import { ingredientLabel, ingredientPickerItem } from '../../utils/ingredientPicker'
import type { IngredientRow } from '../../utils/recipeForm'
import { recipeLimits } from '../../utils/recipeSchema'

// "Needed in this step" (cooking mode, spec 006): pills of the chosen ingredients and a searchable list to pick them
// from (IngredientPicker, #97). Labels as on the blog: `300 g ser żółty`.
const keys = defineModel<string[]>({ required: true })
const props = defineProps<{
  ingredients: IngredientRow[]
  stepNumber: number
  disabled?: boolean
}>()

const { t, locale } = useI18n()
const max = recipeLimits.stepIngredientsMax

const chosen = computed(() =>
  keys.value
    .map((key) => props.ingredients.find((i) => i.key === key))
    .filter((i): i is IngredientRow => i !== undefined),
)
/** An ingredient without a name cannot be chosen (the cooking mode would show an empty pill). */
const items = computed(() =>
  props.ingredients
    .filter((i) => i.name.trim() !== '')
    .map((i) => ingredientPickerItem(i, locale.value)),
)

/** Picked keys in the order of the ingredient list, as the cooking mode shows them. */
const picked = computed({
  get: () => keys.value,
  set: (value: string[]) => {
    const order = props.ingredients.map((i) => i.key)
    keys.value = [...value].sort((a, b) => order.indexOf(a) - order.indexOf(b))
  },
})

function unpick(key: string): void {
  keys.value = keys.value.filter((k) => k !== key)
}
</script>

<template>
  <div class="flex flex-col gap-1.5">
    <span class="text-xs font-medium tracking-wide text-muted uppercase">
      {{ t('recipes.steps.needed') }}
    </span>
    <div class="flex flex-wrap items-center gap-2">
      <span
        v-for="ingredient in chosen"
        :key="ingredient.key"
        class="inline-flex min-w-0 items-center gap-1 rounded-full bg-pill py-1 ps-3 pe-1.5 text-[13px] text-highlighted"
      >
        {{ ingredientLabel(ingredient, locale) }}
        <UButton
          v-if="!disabled"
          icon="i-lucide-x"
          color="neutral"
          variant="ghost"
          size="xs"
          class="relative rounded-full p-0.5 max-md:after:absolute max-md:after:-inset-3 max-md:after:content-['']"
          :aria-label="t('recipes.steps.unpick', { name: ingredient.name, n: stepNumber })"
          @click="unpick(ingredient.key)"
        />
      </span>
      <span v-if="chosen.length === 0 && disabled" class="text-sm text-dimmed">
        {{ t('recipes.steps.noneNeeded') }}
      </span>
      <IngredientPicker
        v-if="!disabled"
        v-model="picked"
        :items="items"
        :label="t('recipes.steps.pick')"
        :aria-label="t('recipes.steps.pickFor', { n: stepNumber })"
        :empty-text="t('recipes.steps.noIngredients')"
        :max="max"
        :max-text="t('recipes.steps.maxIngredients', { max })"
      />
    </div>
  </div>
</template>
