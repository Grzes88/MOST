<script setup lang="ts">
import {
  filterPickerItems,
  limitPickerItems,
  type IngredientPickerItem,
} from '../../utils/ingredientPicker'

// Picker of ingredients (#97): a button "Wybierz składniki" with a magnifier opens a search field and a plain list,
// the picked items have ✓ on the right. The data source is a prop (ingredients of the recipe; the catalog in #91).
const picked = defineModel<string[]>({ required: true })
const props = defineProps<{
  items: IngredientPickerItem[]
  /** Text and accessible name of the button. */
  label: string
  ariaLabel?: string
  /** Shown instead of the list when there is nothing to pick at all. */
  emptyText: string
  /** At most this many picked; the rest of the list is disabled, with `maxText` under it. */
  max?: number
  maxText?: string
  disabled?: boolean
}>()

const { t } = useI18n()
const searchTerm = ref('')
/** The search field gets the focus on opening only on a wide screen; on a phone it would pop up the keyboard. */
const wide = ref(true)

const shown = computed(() =>
  limitPickerItems(filterPickerItems(props.items, searchTerm.value), picked.value, props.max),
)
const atMax = computed(() => props.max !== undefined && picked.value.length >= props.max)
const searchInput = computed(() => ({
  placeholder: t('recipes.picker.search'),
  icon: 'i-lucide-search',
  autofocus: wide.value,
}))

function onOpen(open: boolean): void {
  if (open) wide.value = window.matchMedia('(min-width: 768px)').matches
}
</script>

<template>
  <USelectMenu
    v-model="picked"
    v-model:search-term="searchTerm"
    :items="shown"
    value-key="value"
    multiple
    ignore-filter
    :search-input="searchInput"
    :disabled="disabled"
    :aria-label="ariaLabel ?? label"
    leading-icon="i-lucide-search"
    :trailing="false"
    color="neutral"
    size="sm"
    class="w-auto rounded-full border border-dashed border-accented ring-0 max-md:min-h-11"
    :ui="{ content: 'w-72 max-w-[calc(100vw-1.5rem)]', itemDescription: 'line-clamp-1' }"
    data-testid="ingredient-picker"
    @update:open="onOpen"
  >
    <span class="text-default">{{ label }}</span>
    <template #empty>
      {{ items.length === 0 ? emptyText : t('recipes.picker.noMatches') }}
    </template>
    <template v-if="atMax && maxText" #content-bottom>
      <p class="border-t border-default px-3 py-2 text-xs text-muted" role="status">
        {{ maxText }}
      </p>
    </template>
  </USelectMenu>
</template>
