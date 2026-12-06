import * as z from 'zod'
import { isQuantityText } from './recipeForm'
import { isTimerText } from './recipeTimer'

/** Limits of the API (ContentItem, RecipeDetails, RecipeIngredient, RecipeStep, MediaAsset); spec 005. */
export const recipeLimits = {
  titleMin: 3,
  titleMax: 120,
  slugMax: 120,
  summaryMax: 300,
  tagsMax: 15,
  tagMin: 2,
  tagMax: 40,
  seoTitleMax: 70,
  seoDescriptionMax: 160,
  servingsMin: 1,
  servingsMax: 50,
  prepMax: 1440,
  cookMax: 2880,
  tipMax: 1000,
  ingredientsMax: 60,
  ingredientNameMax: 100,
  unitMax: 20,
  noteMax: 100,
  groupMax: 40,
  stepsMax: 40,
  stepTextMax: 2000,
  timerLabelMax: 40,
  stepIngredientsMax: 20,
  altTextMax: 200,
  categoryNameMin: 2,
  categoryNameMax: 60,
  /** Only a hint: in cooking mode one step is one screen. */
  longStep: 400,
  /** Upload limit of POST media. */
  imageMaxBytes: 10 * 1024 * 1024,
} as const

export const SLUG_PATTERN = /^[a-z0-9]+(-[a-z0-9]+)*$/

export const IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/webp'] as const

/** Translates a message key with parameters (useI18n's `t`; in unit tests any function). */
export type Translate = (key: string, params?: Record<string, unknown>) => string

const L = recipeLimits

const tooLong = (t: Translate, max: number) => t('recipes.validation.tooLong', { max })

/** Title of a new recipe (recipes/new). */
export function recipeTitleSchema(t: Translate) {
  const length = t('recipes.validation.titleLength', { min: L.titleMin, max: L.titleMax })
  return z.string().trim().min(L.titleMin, length).max(L.titleMax, length)
}

/** A tag as the API accepts it: 2–40 characters, lowercase (the panel lowercases what is typed). */
export function isValidTag(tag: string): boolean {
  return tag.length >= L.tagMin && tag.length <= L.tagMax && tag === tag.toLowerCase()
}

/** The whole edit form; the same limits as the API. A draft may leave everything but title and slug empty. */
export function recipeFormSchema(t: Translate) {
  const optionalText = (max: number) => z.string().max(max, tooLong(t, max))
  const range = (min: number, max: number) =>
    z
      .number(t('recipes.validation.number'))
      .int(t('recipes.validation.integer'))
      .min(min, t('recipes.validation.range', { min, max }))
      .max(max, t('recipes.validation.range', { min, max }))
      .nullable()

  return z.object({
    title: recipeTitleSchema(t),
    slug: z
      .string()
      .trim()
      .min(1, t('recipes.validation.slugRequired'))
      .max(L.slugMax, tooLong(t, L.slugMax))
      .regex(SLUG_PATTERN, t('recipes.validation.slugInvalid')),
    summary: optionalText(L.summaryMax),
    tags: z
      .array(
        z
          .string()
          .refine(isValidTag, t('recipes.validation.tagInvalid', { min: L.tagMin, max: L.tagMax })),
      )
      .max(L.tagsMax, t('recipes.validation.tagsTooMany', { max: L.tagsMax })),
    seoTitle: optionalText(L.seoTitleMax),
    seoDescription: optionalText(L.seoDescriptionMax),
    servings: range(L.servingsMin, L.servingsMax),
    prepMinutes: range(0, L.prepMax),
    cookMinutes: range(0, L.cookMax),
    tip: optionalText(L.tipMax),
    ingredients: z
      .array(
        z.object({
          quantity: z.string().refine(isQuantityText, t('recipes.validation.quantity')),
          unit: optionalText(L.unitMax),
          name: z
            .string()
            .trim()
            .min(1, t('recipes.validation.ingredientName'))
            .max(L.ingredientNameMax, tooLong(t, L.ingredientNameMax)),
          note: optionalText(L.noteMax),
          group: optionalText(L.groupMax),
        }),
      )
      .max(L.ingredientsMax, t('recipes.validation.ingredientsTooMany', { max: L.ingredientsMax })),
    steps: z
      .array(
        z.object({
          text: z
            .string()
            .trim()
            .min(1, t('recipes.validation.stepText'))
            .max(L.stepTextMax, tooLong(t, L.stepTextMax)),
          timer: z.string().refine(isTimerText, t('recipes.validation.timer')),
          timerLabel: optionalText(L.timerLabelMax),
          ingredientKeys: z
            .array(z.string())
            .max(
              L.stepIngredientsMax,
              t('recipes.validation.stepIngredientsTooMany', { max: L.stepIngredientsMax }),
            ),
        }),
      )
      .max(L.stepsMax, t('recipes.validation.stepsTooMany', { max: L.stepsMax })),
    coverAltText: optionalText(L.altTextMax),
  })
}

/** Name of a recipe category: 2–60 characters. */
export function categoryNameSchema(t: Translate) {
  const length = t('recipes.validation.categoryNameLength', {
    min: L.categoryNameMin,
    max: L.categoryNameMax,
  })
  return z.string().trim().min(L.categoryNameMin, length).max(L.categoryNameMax, length)
}

/** Checks an image before it is sent: JPEG, PNG or WebP, up to 10 MB. The API checks the content again. */
export function imageFileProblem(file: File): 'type' | 'size' | null {
  if (!(IMAGE_TYPES as readonly string[]).includes(file.type)) {
    return 'type'
  }
  return file.size > L.imageMaxBytes ? 'size' : null
}
