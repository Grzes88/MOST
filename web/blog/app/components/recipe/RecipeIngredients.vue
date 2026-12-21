<script setup lang="ts">
// Ingredients with the servings stepper (quantities scaled), in groups, and "Kopiuj listę zakupów".
import { formatAmount } from '../../../../shared/recipe/ingredient'
import { scaleQuantity } from '~~/lib/blog/quantity'
import type { IngredientGroupView } from '~~/lib/blog/view'

const props = defineProps<{ groups: IngredientGroupView[]; base: number | null }>()
const servings = defineModel<number>('servings', { required: true })
const { t } = useI18n()

const amount = (quantity: number | null, unit: string | null) =>
  formatAmount(scaleQuantity(quantity, props.base, servings.value), unit)

const status = ref('')

async function copyList(): Promise<void> {
  const lines = props.groups.flatMap((group) => [
    ...(group.name ? [`${group.name}:`] : []),
    ...group.items.map((item) =>
      ['-', amount(item.quantity, item.unit), item.name, item.note ? `(${item.note})` : '']
        .filter(Boolean)
        .join(' ')
        .replace(/\u00a0/g, ' '),
    ),
  ])
  status.value = (await copyText(lines.join('\n')))
    ? t('recipe.listCopied')
    : t('recipe.shareFailed')
}
</script>

<template>
  <section
    aria-labelledby="ingredients-title"
    class="rounded-card border border-line p-4 sm:p-6 print:border-0 print:p-0"
  >
    <div class="flex flex-wrap items-center justify-between gap-3">
      <h2 id="ingredients-title" class="text-2xl font-bold">{{ t('recipe.ingredients') }}</h2>
      <RecipeServings v-model="servings" :base="base" class="print-hide" />
    </div>
    <div v-for="(group, index) in groups" :key="index" class="mt-3">
      <h3 v-if="group.name" class="mt-4 mb-1 font-semibold">{{ group.name }}</h3>
      <ul>
        <li
          v-for="item in group.items"
          :key="item.key"
          class="grid grid-cols-[6.5rem_1fr] gap-3 border-b border-line py-2.5 text-sm"
        >
          <span class="font-bold">{{ amount(item.quantity, item.unit) }}</span>
          <span>
            {{ item.name }}
            <span v-if="item.note" class="text-muted">{{
              t('recipe.note', { note: item.note })
            }}</span>
          </span>
        </li>
      </ul>
    </div>
    <button
      type="button"
      class="print-hide mt-4 flex min-h-11 w-full cursor-pointer items-center justify-center rounded-lg border border-line-strong bg-soft font-semibold text-brand hover:bg-brand-soft"
      @click="copyList"
    >
      {{ t('recipe.copyList') }}
    </button>
    <p role="status" class="print-hide mt-2 min-h-5 text-center text-sm text-muted">{{ status }}</p>
  </section>
</template>
