<script setup lang="ts">
import type { RecipeFormState } from '../../utils/recipeForm'

const state = defineModel<RecipeFormState>({ required: true })
defineProps<{ disabled?: boolean }>()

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
      <div v-if="state.ingredients.length > 0" class="overflow-x-auto">
        <table class="w-full min-w-[640px] border-separate border-spacing-y-1.5">
          <thead>
            <tr class="text-start text-xs font-medium text-muted">
              <th v-if="!disabled" class="w-14" />
              <th class="w-[90px] ps-1 text-start font-medium">
                {{ t('recipes.ingredients.quantity') }}
              </th>
              <th class="w-[110px] ps-1 text-start font-medium">
                {{ t('recipes.ingredients.unit') }}
              </th>
              <th class="ps-1 text-start font-medium">{{ t('recipes.ingredients.name') }}</th>
              <th class="w-[160px] ps-1 text-start font-medium">
                {{ t('recipes.ingredients.note') }}
              </th>
              <th v-if="showGroups" class="w-[130px] ps-1 text-start font-medium">
                {{ t('recipes.ingredients.group') }}
              </th>
              <th v-if="!disabled" class="w-11" />
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="(ingredient, index) in state.ingredients"
              :key="ingredient.key"
              v-bind="disabled ? {} : drag.target(index)"
              :class="drag.over.value === index ? 'bg-pill' : ''"
            >
              <td v-if="!disabled" class="align-top">
                <RecipeReorderButtons
                  :index="index"
                  :count="state.ingredients.length"
                  :grip="drag.handle(index)"
                  :up-label="t('recipes.ingredients.moveUp', { name: rowLabel(index) })"
                  :down-label="t('recipes.ingredients.moveDown', { name: rowLabel(index) })"
                  :grip-label="t('recipes.reorder.grip')"
                  @move="move"
                />
              </td>
              <td class="px-1 align-top">
                <UFormField :name="`ingredients.${index}.quantity`">
                  <UInput
                    v-model="ingredient.quantity"
                    inputmode="decimal"
                    class="w-full"
                    :aria-label="t('recipes.ingredients.quantityOf', { name: rowLabel(index) })"
                  />
                </UFormField>
              </td>
              <td class="px-1 align-top">
                <UFormField :name="`ingredients.${index}.unit`">
                  <UInput
                    v-model="ingredient.unit"
                    :list="`${uid}-units`"
                    class="w-full"
                    :aria-label="t('recipes.ingredients.unitOf', { name: rowLabel(index) })"
                  />
                </UFormField>
              </td>
              <td class="px-1 align-top">
                <UFormField :name="`ingredients.${index}.name`">
                  <UInput
                    v-model="ingredient.name"
                    class="w-full"
                    :aria-label="t('recipes.ingredients.nameOf', { n: index + 1 })"
                  />
                </UFormField>
              </td>
              <td class="px-1 align-top">
                <UFormField :name="`ingredients.${index}.note`">
                  <UInput
                    v-model="ingredient.note"
                    class="w-full"
                    :aria-label="t('recipes.ingredients.noteOf', { name: rowLabel(index) })"
                  />
                </UFormField>
              </td>
              <td v-if="showGroups" class="px-1 align-top">
                <UFormField :name="`ingredients.${index}.group`">
                  <UInput
                    v-model="ingredient.group"
                    class="w-full"
                    :aria-label="t('recipes.ingredients.groupOf', { name: rowLabel(index) })"
                  />
                </UFormField>
              </td>
              <td v-if="!disabled" class="align-top">
                <UButton
                  icon="i-lucide-trash-2"
                  color="neutral"
                  variant="ghost"
                  :aria-label="t('recipes.ingredients.remove', { name: rowLabel(index) })"
                  @click="remove(index)"
                />
              </td>
            </tr>
          </tbody>
        </table>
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
          class="border border-dashed border-accented ring-0"
          :label="t('recipes.ingredients.add')"
          @click="add"
        />
        <USwitch v-model="showGroups" :label="t('recipes.ingredients.groups')" />
      </div>
    </div>
  </UCard>
</template>
