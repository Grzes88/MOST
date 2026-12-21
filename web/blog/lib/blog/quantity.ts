// Servings scaling of the blog: ingredient quantities are for the recipe's base servings (Delivery API); the reader
// picks 1–12 servings (more when the recipe itself is for more) and every quantity is scaled. Formatting of the
// amount is shared with the panel: web/shared/recipe/ingredient.ts.

export const MIN_SERVINGS = 1
export const DEFAULT_MAX_SERVINGS = 12

/** The largest number of servings the reader can pick for a recipe of `base` servings. */
export function maxServings(base: number | null): number {
  return Math.max(DEFAULT_MAX_SERVINGS, base ?? 0)
}

/** Picked servings kept within 1…maxServings(base); anything that is not a whole number falls back to the base. */
export function clampServings(value: unknown, base: number | null): number {
  const fallback = base ?? MIN_SERVINGS
  const number = typeof value === 'number' ? value : Number(value)
  if (!Number.isInteger(number)) return fallback
  return Math.min(maxServings(base), Math.max(MIN_SERVINGS, number))
}

/** A quantity for `servings` instead of `base`; null ("do smaku") stays null. */
export function scaleQuantity(
  quantity: number | null,
  base: number | null,
  servings: number,
): number | null {
  if (quantity === null) return null
  if (!base || base === servings) return quantity
  return (quantity * servings) / base
}
