<script setup lang="ts">
import type { IngredientRow } from '../../utils/recipeForm'

// "Needed in this step" (cooking mode, spec 006): pills of the chosen ingredients and a list to pick them from.
const keys = defineModel<string[]>({ required: true })
const props = defineProps<{
  ingredients: IngredientRow[]
  stepNumber: number
  disabled?: boolean
}>()

const { t } = useI18n()
// Inside a form field every UCheckbox would take the field's id, and all labels would point at the first box.
const idPrefix = useId()

/** Quantity, unit and name, e.g. "400 g biała kiełbasa". */
function label(ingredient: IngredientRow): string {
  return [ingredient.quantity, ingredient.unit, ingredient.name]
    .map((part) => part.trim())
    .filter((part) => part !== '')
    .join(' ')
}

const chosen = computed(() =>
  keys.value
    .map((key) => props.ingredients.find((i) => i.key === key))
    .filter((i): i is IngredientRow => i !== undefined),
)
/** An ingredient without a name cannot be chosen (the cooking mode would show an empty pill). */
const choosable = computed(() => props.ingredients.filter((i) => i.name.trim() !== ''))

function toggle(key: string, on: boolean): void {
  if (on && !keys.value.includes(key)) {
    // In the order of the ingredient list, as the cooking mode shows them.
    const order = props.ingredients.map((i) => i.key)
    keys.value = [...keys.value, key].sort((a, b) => order.indexOf(a) - order.indexOf(b))
  } else if (!on) {
    keys.value = keys.value.filter((k) => k !== key)
  }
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
        class="inline-flex items-center gap-1 rounded-full bg-pill py-1 ps-3 pe-1.5 text-[13px] text-highlighted"
      >
        {{ label(ingredient) }}
        <UButton
          v-if="!disabled"
          icon="i-lucide-x"
          color="neutral"
          variant="ghost"
          size="xs"
          class="relative rounded-full p-0.5 max-md:after:absolute max-md:after:-inset-3 max-md:after:content-['']"
          :aria-label="t('recipes.steps.unpick', { name: ingredient.name, n: stepNumber })"
          @click="toggle(ingredient.key, false)"
        />
      </span>
      <span v-if="chosen.length === 0 && disabled" class="text-sm text-dimmed">
        {{ t('recipes.steps.noneNeeded') }}
      </span>
      <UPopover v-if="!disabled">
        <UButton
          icon="i-lucide-list-plus"
          color="neutral"
          variant="outline"
          size="sm"
          class="rounded-full border border-dashed border-accented ring-0 max-md:min-h-11"
          :label="t('recipes.steps.pick')"
          :aria-label="t('recipes.steps.pickFor', { n: stepNumber })"
        />
        <template #content>
          <div class="flex max-h-72 w-72 flex-col gap-1 overflow-y-auto p-3">
            <p v-if="choosable.length === 0" class="text-sm text-muted">
              {{ t('recipes.steps.noIngredients') }}
            </p>
            <UCheckbox
              v-for="ingredient in choosable"
              :id="`${idPrefix}-${ingredient.key}`"
              :key="ingredient.key"
              :model-value="keys.includes(ingredient.key)"
              :label="label(ingredient)"
              class="py-1"
              @update:model-value="(value) => toggle(ingredient.key, value === true)"
            />
          </div>
        </template>
      </UPopover>
    </div>
  </div>
</template>
