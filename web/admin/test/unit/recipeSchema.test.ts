import { describe, expect, it } from 'vitest'
import {
  categoryNameSchema,
  imageFileProblem,
  recipeFormSchema,
  recipeLimits,
  recipeTitleSchema,
} from '../../layers/content/app/utils/recipeSchema'
import {
  fromLocalDateTimeInput,
  isFutureLocalDateTime,
  toLocalDateTimeInput,
} from '../../layers/content/app/utils/recipePublishAt'

const t = (key: string) => key

function valid() {
  return {
    title: 'Żurek',
    slug: 'zurek',
    summary: '',
    tags: ['wielkanoc'],
    seoTitle: '',
    seoDescription: '',
    servings: null,
    prepMinutes: null,
    cookMinutes: null,
    tip: '',
    ingredients: [{ quantity: '1,5', unit: 'kg', name: 'kiełbasa', note: '', group: '' }],
    steps: [{ text: 'Gotuj.', timer: '20:00', timerLabel: '', ingredientKeys: [] }],
    coverAltText: '',
  }
}

/** Paths of the problems the schema reports, as UForm names the fields. */
function problems(value: unknown): string[] {
  const result = recipeFormSchema(t).safeParse(value)
  return result.success ? [] : result.error.issues.map((i) => i.path.join('.'))
}

describe('recipe form schema', () => {
  it('accepts a draft with only a title and an address', () => {
    expect(problems({ ...valid(), ingredients: [], steps: [], tags: [] })).toEqual([])
  })

  it('applies the limits of the API', () => {
    expect(problems({ ...valid(), title: 'Ab' })).toEqual(['title'])
    expect(problems({ ...valid(), title: 'x'.repeat(recipeLimits.titleMax + 1) })).toEqual([
      'title',
    ])
    expect(problems({ ...valid(), slug: 'Żurek ' })).toEqual(['slug'])
    expect(problems({ ...valid(), slug: 'zurek--zakwas' })).toEqual(['slug'])
    expect(problems({ ...valid(), summary: 'x'.repeat(301) })).toEqual(['summary'])
    expect(problems({ ...valid(), seoTitle: 'x'.repeat(71) })).toEqual(['seoTitle'])
    expect(problems({ ...valid(), seoDescription: 'x'.repeat(161) })).toEqual(['seoDescription'])
    expect(problems({ ...valid(), servings: 0 })).toEqual(['servings'])
    expect(problems({ ...valid(), servings: 51 })).toEqual(['servings'])
    expect(problems({ ...valid(), cookMinutes: 2881 })).toEqual(['cookMinutes'])
    expect(problems({ ...valid(), tip: 'x'.repeat(1001) })).toEqual(['tip'])
    expect(problems({ ...valid(), tags: Array.from({ length: 16 }, (_, i) => `tag${i}`) })).toEqual(
      ['tags'],
    )
    expect(problems({ ...valid(), tags: ['Wielkanoc', 'a'] })).toEqual(['tags.0', 'tags.1'])
    expect(problems({ ...valid(), coverAltText: 'x'.repeat(201) })).toEqual(['coverAltText'])
  })

  it('names the ingredient and step fields that are wrong', () => {
    const value = valid()
    value.ingredients[0]!.name = ' '
    value.ingredients[0]!.quantity = 'pół'
    value.steps[0]!.text = ''
    value.steps[0]!.timer = '5:75'

    expect(problems(value)).toEqual([
      'ingredients.0.quantity',
      'ingredients.0.name',
      'steps.0.text',
      'steps.0.timer',
    ])
  })

  it('limits the number of ingredients, steps and ingredients of a step', () => {
    const ingredient = valid().ingredients[0]!
    const step = valid().steps[0]!
    expect(problems({ ...valid(), ingredients: Array(61).fill(ingredient) })).toEqual([
      'ingredients',
    ])
    expect(problems({ ...valid(), steps: Array(41).fill(step) })).toEqual(['steps'])
    expect(
      problems({
        ...valid(),
        steps: [{ ...step, ingredientKeys: Array.from({ length: 21 }, (_, i) => `k${i}`) }],
      }),
    ).toEqual(['steps.0.ingredientKeys'])
  })

  it('checks the title of a new recipe and category names', () => {
    expect(recipeTitleSchema(t).safeParse('  Żurek  ').data).toBe('Żurek')
    expect(recipeTitleSchema(t).safeParse('Ab').success).toBe(false)
    expect(categoryNameSchema(t).safeParse('Z').success).toBe(false)
    expect(categoryNameSchema(t).safeParse('Zupy').success).toBe(true)
  })

  it('checks images before they are sent', () => {
    const file = (type: string, size: number) =>
      Object.defineProperty(new File(['x'], 'a', { type }), 'size', { value: size })

    expect(imageFileProblem(file('image/jpeg', 1000))).toBeNull()
    expect(imageFileProblem(file('image/webp', 10 * 1024 * 1024))).toBeNull()
    expect(imageFileProblem(file('image/gif', 1000))).toBe('type')
    expect(imageFileProblem(file('image/png', 10 * 1024 * 1024 + 1))).toBe('size')
  })
})

describe('publication date in the browser time zone', () => {
  it('sends the local date and time as a UTC instant', () => {
    expect(fromLocalDateTimeInput('2026-11-28T08:00')).toBe(
      new Date(2026, 10, 28, 8, 0).toISOString(),
    )
    expect(fromLocalDateTimeInput('')).toBeNull()
    expect(fromLocalDateTimeInput('28.11.2026 08:00')).toBeNull()
  })

  it('shows a UTC instant as local date and time, and reads it back', () => {
    const iso = new Date(2026, 11, 24, 18, 30).toISOString()
    expect(toLocalDateTimeInput(iso)).toBe('2026-12-24T18:30')
    expect(fromLocalDateTimeInput(toLocalDateTimeInput(iso))).toBe(iso)
    expect(toLocalDateTimeInput(null)).toBe('')
  })

  it('tells whether the date schedules the recipe', () => {
    const now = new Date(2026, 11, 6, 20, 0)
    expect(isFutureLocalDateTime('2026-12-06T20:01', now)).toBe(true)
    expect(isFutureLocalDateTime('2026-12-06T19:59', now)).toBe(false)
    expect(isFutureLocalDateTime('', now)).toBe(false)
  })
})
