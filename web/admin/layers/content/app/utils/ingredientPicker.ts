// Logic of the ingredient picker (IngredientPicker): items labelled like an ingredient line on the blog, search
// without Polish diacritics and with loose endings, and the limit of picked items. Tests: test/unit/ingredientPicker.test.ts.
import { ingredientLine } from '../../../../../shared/recipe/ingredient'
import { matchesQuery } from '../../../../../shared/text/search'
import { parseQuantity, type IngredientRow } from './recipeForm'

/** One position of the picker; the data source (ingredients of the recipe, later the catalog) builds them. */
export interface IngredientPickerItem {
  value: string
  /** What the list and the pill show: `300 g ser żółty`. */
  label: string
  /** A second line in the list (the ingredient's note). */
  description?: string
  /** The text the search looks in. */
  searchText: string
  disabled?: boolean
}

/**
 * An ingredient of the form as the blog shows it: `300 g ser żółty`, `2 jajka`, `pieprz` (number in the panel's
 * language). A quantity that is not a number yet (being typed) is shown as typed.
 */
export function ingredientLabel(row: IngredientRow, locale = 'pl'): string {
  const unit = row.unit.trim()
  const name = row.name.trim()
  const quantity = parseQuantity(row.quantity)
  if (quantity === undefined) {
    return [row.quantity.trim(), unit, name].filter(Boolean).join(' ')
  }
  return ingredientLine({ quantity, unit: unit || null, name }, locale)
}

/** A picker item for an ingredient of the recipe: label like on the blog, searched by name and note. */
export function ingredientPickerItem(row: IngredientRow, locale = 'pl'): IngredientPickerItem {
  const note = row.note.trim()
  return {
    value: row.key,
    label: ingredientLabel(row, locale),
    description: note || undefined,
    searchText: [row.name, note].join(' '),
  }
}

/** Items matching the search (all for an empty query), in their order. */
export function filterPickerItems(
  items: IngredientPickerItem[],
  query: string,
): IngredientPickerItem[] {
  return items.filter((item) => matchesQuery(item.searchText, query))
}

/** With `max` picked, the items not picked yet are disabled (picked ones can still be unpicked). */
export function limitPickerItems(
  items: IngredientPickerItem[],
  picked: readonly string[],
  max: number | undefined,
): IngredientPickerItem[] {
  if (max === undefined || picked.length < max) return items
  return items.map((item) => (picked.includes(item.value) ? item : { ...item, disabled: true }))
}
