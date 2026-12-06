import type { Difficulty, MediaAsset, Recipe, RecipeUpdate } from '~/utils/api/types'
import { formatTimer, parseTimer } from './recipeTimer'

/**
 * The recipe edit form and its mapping to the API.
 *
 * Ingredient keys: every ingredient row has a key from the start. A new row gets one in the panel
 * (`crypto.randomUUID()`), so a step can point to it ("Needed in this step") before the first save; keys that came
 * from the API are sent back unchanged. Moving a row never changes its key; removing a row removes its key from
 * every step at once.
 */

export interface IngredientRow {
  key: string
  /** As typed: `500`, `1,5`, `0.25`; empty = no quantity ("to taste"). */
  quantity: string
  unit: string
  name: string
  note: string
  group: string
}

export interface StepRow {
  /** Only for rendering lists (v-for key); never sent. */
  id: string
  text: string
  /** As typed: `20`, `mm:ss`, `hh:mm:ss`; empty = no timer. */
  timer: string
  timerLabel: string
  ingredientKeys: string[]
}

export interface RecipeFormState {
  title: string
  slug: string
  summary: string
  categoryId: string | undefined
  tags: string[]
  servings: number | null
  prepMinutes: number | null
  cookMinutes: number | null
  difficulty: Difficulty | undefined
  tip: string
  ingredients: IngredientRow[]
  steps: StepRow[]
  seoTitle: string
  seoDescription: string
  cover: MediaAsset | null
  /** Saved on the image (PUT media/{id}), not on the recipe. */
  coverAltText: string
}

export function newKey(): string {
  return crypto.randomUUID()
}

export function emptyIngredient(): IngredientRow {
  return { key: newKey(), quantity: '', unit: '', name: '', note: '', group: '' }
}

export function emptyStep(): StepRow {
  return { id: newKey(), text: '', timer: '', timerLabel: '', ingredientKeys: [] }
}

/** `1,5` / `1.5` → 1.5; empty → null; not a positive number → undefined. */
export function parseQuantity(text: string): number | null | undefined {
  const value = text.trim().replace(',', '.')
  if (value === '') {
    return null
  }
  if (!/^\d+(\.\d+)?$/.test(value)) {
    return undefined
  }
  const number = Number(value)
  return number > 0 ? number : undefined
}

export function isQuantityText(text: string): boolean {
  return parseQuantity(text) !== undefined
}

export function formatQuantity(quantity: number | null, decimalSeparator = ','): string {
  return quantity === null ? '' : String(quantity).replace('.', decimalSeparator)
}

/** The form for a recipe from GET recipes/{id}. */
export function toFormState(recipe: Recipe, decimalSeparator = ','): RecipeFormState {
  const details = recipe.recipe
  return {
    title: recipe.title,
    slug: recipe.slug,
    summary: recipe.summary ?? '',
    categoryId: recipe.categoryId ?? undefined,
    tags: [...recipe.tags],
    servings: details.servings,
    prepMinutes: details.prepMinutes,
    cookMinutes: details.cookMinutes,
    difficulty: details.difficulty ?? undefined,
    tip: details.tip ?? '',
    ingredients: details.ingredients.map((i) => ({
      key: i.key ?? newKey(),
      quantity: formatQuantity(i.quantity, decimalSeparator),
      unit: i.unit ?? '',
      name: i.name,
      note: i.note ?? '',
      group: i.group ?? '',
    })),
    steps: details.steps.map((s) => ({
      id: newKey(),
      text: s.text,
      timer: formatTimer(s.timerSeconds),
      timerLabel: s.timerLabel ?? '',
      ingredientKeys: [...s.ingredientKeys],
    })),
    seoTitle: recipe.seoTitle ?? '',
    seoDescription: recipe.seoDescription ?? '',
    cover: recipe.coverImage,
    coverAltText: recipe.coverImage?.altText ?? '',
  }
}

const orNull = (text: string): string | null => (text.trim() === '' ? null : text.trim())

/** Body of PUT recipes/{id}; call it after the form schema passed (quantities and timers are valid). */
export function toRecipeUpdate(state: RecipeFormState, version: number): RecipeUpdate {
  const keys = new Set(state.ingredients.map((i) => i.key))
  return {
    version,
    title: state.title.trim(),
    slug: state.slug.trim(),
    summary: orNull(state.summary),
    categoryId: state.categoryId ?? null,
    tags: [...state.tags],
    seoTitle: orNull(state.seoTitle),
    seoDescription: orNull(state.seoDescription),
    coverImageId: state.cover?.id ?? null,
    recipe: {
      servings: state.servings,
      prepMinutes: state.prepMinutes,
      cookMinutes: state.cookMinutes,
      difficulty: state.difficulty ?? null,
      tip: orNull(state.tip),
      ingredients: state.ingredients.map((i) => ({
        key: i.key,
        quantity: parseQuantity(i.quantity) ?? null,
        unit: orNull(i.unit),
        name: i.name.trim(),
        note: orNull(i.note),
        group: orNull(i.group),
      })),
      steps: state.steps.map((s) => ({
        text: s.text.trim(),
        timerSeconds: parseTimer(s.timer) ?? null,
        timerLabel: orNull(s.timerLabel),
        ingredientKeys: s.ingredientKeys.filter((key) => keys.has(key)),
      })),
    },
  }
}

/** Moves an item within a list in place (drag and drop, up/down buttons). */
export function moveItem<T>(list: T[], from: number, to: number): void {
  if (from === to || from < 0 || to < 0 || from >= list.length || to >= list.length) {
    return
  }
  const [item] = list.splice(from, 1)
  list.splice(to, 0, item as T)
}

/** Removes an ingredient and its key from "Needed in this step" of every step. */
export function removeIngredient(state: RecipeFormState, index: number): void {
  const [removed] = state.ingredients.splice(index, 1)
  if (!removed) {
    return
  }
  for (const step of state.steps) {
    step.ingredientKeys = step.ingredientKeys.filter((key) => key !== removed.key)
  }
}

/** Fields still missing for publication, as the API checks them (content.recipe_incomplete). */
export type MissingField =
  | 'title'
  | 'summary'
  | 'categoryId'
  | 'servings'
  | 'ingredients'
  | 'steps'
  | 'cover'
  | 'coverAltText'

export function missingForPublication(state: RecipeFormState): MissingField[] {
  const missing: MissingField[] = []
  if (state.title.trim().length < 3) missing.push('title')
  if (state.summary.trim() === '') missing.push('summary')
  if (!state.categoryId) missing.push('categoryId')
  if (!state.servings) missing.push('servings')
  if (state.ingredients.length === 0) missing.push('ingredients')
  if (state.steps.length === 0) missing.push('steps')
  if (!state.cover) missing.push('cover')
  else if (state.coverAltText.trim() === '') missing.push('coverAltText')
  return missing
}

/**
 * Field name of the form for a field name in an API error: `recipe.Ingredients[0].Name` → `ingredients.0.name`,
 * `recipe.steps[1].timerSeconds` → `steps.1.timer`, `recipe.coverImage` → `cover`.
 */
export function formFieldName(apiName: string): string {
  const path = apiName
    .replace(/\[(\d+)\]/g, '.$1')
    .split('.')
    .filter((part) => part !== '')
    .map((part) => part.charAt(0).toLowerCase() + part.slice(1))
  if (path[0] === 'recipe') {
    path.shift()
  }
  const last = path.at(-1)
  if (last === 'timerSeconds') path[path.length - 1] = 'timer'
  if (path.length === 1 && (last === 'coverImage' || last === 'coverImageId')) return 'cover'
  return path.join('.')
}
