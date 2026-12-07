<script setup lang="ts">
import type { RecipeFormState } from '../../utils/recipeForm'

const state = defineModel<RecipeFormState>({ required: true })
const props = defineProps<{ disabled?: boolean }>()

const { t } = useI18n()
const uid = useId()

/** Ingredient groups (e.g. "Ciasto", "Krem") are optional: the column shows when asked for or already used. */
const showGroups = ref(state.value.ingredients.some((i) => i.group.trim() !== ''))
/** Unit suggestions for the datalist; free text is allowed. */
const units = computed(() =>
  t('recipes.ingredients.unitSuggestions')
    .split(',')
    .map((u) => u.trim()),
)

/**
 * Columns of a row once the card is wide enough (container query @2xl, 42rem): the same widths as the former
 * table. Narrower (phone, and the left column on a 1024 px screen) every ingredient is a card of its own.
 * Literal strings, so Tailwind sees the classes.
 */
const columns = computed(() => {
  if (props.disabled) {
    return showGroups.value
      ? '@2xl:grid-cols-[90px_110px_minmax(120px,1fr)_160px_130px]'
      : '@2xl:grid-cols-[90px_110px_minmax(120px,1fr)_160px]'
  }
  return showGroups.value
    ? '@2xl:grid-cols-[56px_90px_110px_minmax(120px,1fr)_160px_130px_44px]'
    : '@2xl:grid-cols-[56px_90px_110px_minmax(120px,1fr)_160px_44px]'
})

function move(from: number, to: number): void {
  moveItem(state.value.ingredients, from, to)
}
const drag = useDragReorder(move)

function add(): void {
  state.value.ingredients.push(emptyIngredient())
}

function remove(index: number): void {
  removeIngredient(state.value, index)
}

const rowLabel = (index: number) =>
  state.value.ingredients[index]?.name.trim() || t('recipes.ingredients.row', { n: index + 1 })

/** Field labels are visible on the cards and only for screen readers in the row layout (with headers). */
const fieldUi = { label: 'text-xs font-medium text-muted @2xl:sr-only' }
</script>

<template>
  <UCard :ui="{ header: 'flex flex-wrap items-center gap-x-4 gap-y-1 text-[17px]' }">
    <template #header>
      <span class="me-auto">{{ t('recipes.ingredients.title') }}</span>
      <span class="text-xs font-normal text-muted">{{
        t('recipes.ingredients.quantityHint')
      }}</span>
    </template>

    <div class="flex flex-col gap-3">
      <div v-if="state.ingredients.length > 0" class="@container">
        <div class="@2xl:overflow-x-auto">
          <div
            aria-hidden="true"
            class="hidden gap-x-2 pb-1 text-xs font-medium text-muted @2xl:grid"
            :class="columns"
          >
            <span v-if="!disabled" />
            <span class="ps-1">{{ t('recipes.ingredients.quantity') }}</span>
            <span class="ps-1">{{ t('recipes.ingredients.unit') }}</span>
            <span class="ps-1">{{ t('recipes.ingredients.name') }}</span>
            <span class="ps-1">{{ t('recipes.ingredients.note') }}</span>
            <span v-if="showGroups" class="ps-1">{{ t('recipes.ingredients.group') }}</span>
            <span v-if="!disabled" />
          </div>
          <ol class="flex flex-col gap-3 @2xl:gap-1.5">
            <li
              v-for="(ingredient, index) in state.ingredients"
              :key="ingredient.key"
              data-testid="ingredient-row"
              v-bind="disabled ? {} : drag.target(index)"
              class="grid grid-cols-2 items-start gap-x-2 gap-y-3 rounded-md border border-default p-3 @2xl:gap-y-0 @2xl:border-0 @2xl:p-0"
              :class="[columns, drag.over.value === index ? 'bg-pill' : '']"
            >
              <!-- Card: number, reorder and remove on top; row: the first and the last column. -->
              <div
                v-if="!disabled"
                class="col-span-2 flex items-center gap-1 @2xl:col-span-1 @2xl:contents"
              >
                <span class="me-auto text-sm font-semibold text-muted @2xl:hidden">
                  {{ t('recipes.ingredients.rowTitle', { n: index + 1 }) }}
                </span>
                <RecipeReorderButtons
                  :index="index"
                  :count="state.ingredients.length"
                  :grip="drag.handle(index)"
                  :up-label="t('recipes.ingredients.moveUp', { name: rowLabel(index) })"
                  :down-label="t('recipes.ingredients.moveDown', { name: rowLabel(index) })"
                  :grip-label="t('recipes.reorder.grip')"
                  @move="move"
                />
                <UButton
                  icon="i-lucide-trash-2"
                  color="neutral"
                  variant="ghost"
                  class="size-11 justify-center @2xl:order-last"
                  :aria-label="t('recipes.ingredients.remove', { name: rowLabel(index) })"
                  @click="remove(index)"
                />
              </div>
              <UFormField
                :name="`ingredients.${index}.quantity`"
                :label="t('recipes.ingredients.quantity')"
                :ui="fieldUi"
                class="min-w-0 @2xl:px-1"
              >
                <UInput
                  v-model="ingredient.quantity"
                  inputmode="decimal"
                  class="w-full"
                  :aria-label="t('recipes.ingredients.quantityOf', { name: rowLabel(index) })"
                />
              </UFormField>
              <UFormField
                :name="`ingredients.${index}.unit`"
                :label="t('recipes.ingredients.unit')"
                :ui="fieldUi"
                class="min-w-0 @2xl:px-1"
              >
                <UInput
                  v-model="ingredient.unit"
                  :list="`${uid}-units`"
                  class="w-full"
                  :aria-label="t('recipes.ingredients.unitOf', { name: rowLabel(index) })"
                />
              </UFormField>
              <UFormField
                :name="`ingredients.${index}.name`"
                :label="t('recipes.ingredients.name')"
                :ui="fieldUi"
                class="col-span-2 min-w-0 @2xl:col-span-1 @2xl:px-1"
              >
                <UInput
                  v-model="ingredient.name"
                  class="w-full"
                  :aria-label="t('recipes.ingredients.nameOf', { n: index + 1 })"
                />
              </UFormField>
              <UFormField
                :name="`ingredients.${index}.note`"
                :label="t('recipes.ingredients.note')"
                :ui="fieldUi"
                class="col-span-2 min-w-0 @2xl:col-span-1 @2xl:px-1"
              >
                <UInput
                  v-model="ingredient.note"
                  class="w-full"
                  :aria-label="t('recipes.ingredients.noteOf', { name: rowLabel(index) })"
                />
              </UFormField>
              <UFormField
                v-if="showGroups"
                :name="`ingredients.${index}.group`"
                :label="t('recipes.ingredients.group')"
                :ui="fieldUi"
                class="col-span-2 min-w-0 @2xl:col-span-1 @2xl:px-1"
              >
                <UInput
                  v-model="ingredient.group"
                  class="w-full"
                  :aria-label="t('recipes.ingredients.groupOf', { name: rowLabel(index) })"
                />
              </UFormField>
            </li>
          </ol>
        </div>
        <datalist :id="`${uid}-units`">
          <option v-for="unit in units" :key="unit" :value="unit" />
        </datalist>
      </div>
      <p v-else class="text-sm text-muted">{{ t('recipes.ingredients.empty') }}</p>

      <UFormField name="ingredients" />

      <div v-if="!disabled" class="flex flex-wrap items-center gap-3">
        <UButton
          icon="i-lucide-plus"
          color="neutral"
          variant="outline"
          class="border border-dashed border-accented ring-0 max-sm:w-full max-sm:justify-center"
          :label="t('recipes.ingredients.add')"
          @click="add"
        />
        <USwitch
          v-model="showGroups"
          :label="t('recipes.ingredients.groups')"
          :ui="{ root: 'min-h-11 items-center' }"
        />
      </div>
    </div>
  </UCard>
</template>
