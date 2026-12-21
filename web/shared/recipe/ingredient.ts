// An ingredient line of a recipe as the reader reads it (`500 ml zakwasu`, `2 jajka`, `pieprz`), shared by the blog
// (ingredient list, cooking mode, JSON-LD) and the panel (ingredients of a step). Pure TypeScript, no Vue.
// Tests: web/admin/test/unit/sharedIngredient.test.ts.

const formatters = new Map<string, Intl.NumberFormat>()

/** A quantity: `0,5`, `1,25`, `13` (whole from 10 up), in the given language. */
export function formatQuantity(quantity: number, locale = 'pl-PL'): string {
  const rounded = quantity >= 10 ? Math.round(quantity) : Math.round(quantity * 100) / 100
  let formatter = formatters.get(locale)
  if (!formatter) {
    formatter = new Intl.NumberFormat(locale, { maximumFractionDigits: 2, useGrouping: false })
    formatters.set(locale, formatter)
  }
  return formatter.format(rounded)
}

/** The amount part of an ingredient line: `500 ml`, `4 szt.`, `2`, or '' without a quantity. Non-breaking space. */
export function formatAmount(
  quantity: number | null,
  unit: string | null,
  locale = 'pl-PL',
): string {
  if (quantity === null) return unit ?? ''
  const number = formatQuantity(quantity, locale)
  return unit ? `${number}\u00a0${unit}` : number
}

export interface IngredientLineParts {
  quantity: number | null
  unit: string | null
  name: string
}

/** Amount and name: `500 ml zakwasu`, `pieprz` (no quantity: the name alone). Non-breaking space in the amount. */
export function ingredientLine(ingredient: IngredientLineParts, locale = 'pl-PL'): string {
  return [formatAmount(ingredient.quantity, ingredient.unit, locale), ingredient.name]
    .filter(Boolean)
    .join(' ')
}
