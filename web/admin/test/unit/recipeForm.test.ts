import { describe, expect, it } from 'vitest'
import {
  emptyIngredient,
  emptyStep,
  formFieldName,
  missingForPublication,
  moveItem,
  parseQuantity,
  removeIngredient,
  toFormState,
  toRecipeUpdate,
} from '../../layers/content/app/utils/recipeForm'
import type { Recipe } from '~/utils/api/types'

const SAUSAGE = '0193a5f2-7c1e-7b2a-9d3e-222222222222'
const SOUR = '0193a5f2-7c1e-7b2a-9d3e-111111111111'

function recipe(): Recipe {
  return {
    id: 'r-1',
    title: 'Żurek na domowym zakwasie',
    slug: 'zurek-na-domowym-zakwasie',
    summary: 'Kwaśny i aromatyczny.',
    categoryId: 'c-1',
    tags: ['wielkanoc'],
    status: 'Draft',
    publishedAt: null,
    seoTitle: null,
    seoDescription: null,
    coverImage: {
      id: 'img-1',
      contentType: 'image/jpeg',
      width: 1600,
      height: 900,
      sizeBytes: 1000,
      altText: 'Żurek w misce',
      variants: [{ url: 'https://media/400.webp', width: 400, height: 225 }],
      createdAt: '2026-12-01T10:00:00Z',
    },
    recipe: {
      servings: 4,
      prepMinutes: 30,
      cookMinutes: 60,
      difficulty: 'Easy',
      tip: null,
      ingredients: [
        { key: SOUR, quantity: 500, unit: 'ml', name: 'zakwas na żurek', note: null, group: null },
        {
          key: SAUSAGE,
          quantity: 1.5,
          unit: 'kg',
          name: 'biała kiełbasa',
          note: 'surowa',
          group: null,
        },
      ],
      steps: [
        {
          text: 'Kiełbasę zalej wodą.',
          timerSeconds: 1200,
          timerLabel: 'gotowanie kiełbasy',
          ingredientKeys: [SAUSAGE],
        },
        {
          text: 'Wlej zakwas.',
          timerSeconds: null,
          timerLabel: null,
          ingredientKeys: [SOUR, SAUSAGE],
        },
      ],
    },
    createdAt: '2026-12-01T10:00:00Z',
    createdBy: 'u-1',
    updatedAt: '2026-12-01T10:00:00Z',
    updatedBy: 'u-1',
    version: 752,
  }
}

describe('form ↔ API', () => {
  it('sends back the recipe it read, with the same keys, version and cover', () => {
    const update = toRecipeUpdate(toFormState(recipe()), 752)

    expect(update).toEqual({
      version: 752,
      title: 'Żurek na domowym zakwasie',
      slug: 'zurek-na-domowym-zakwasie',
      summary: 'Kwaśny i aromatyczny.',
      categoryId: 'c-1',
      tags: ['wielkanoc'],
      seoTitle: null,
      seoDescription: null,
      coverImageId: 'img-1',
      recipe: {
        servings: 4,
        prepMinutes: 30,
        cookMinutes: 60,
        difficulty: 'Easy',
        tip: null,
        ingredients: [
          {
            key: SOUR,
            quantity: 500,
            unit: 'ml',
            name: 'zakwas na żurek',
            note: null,
            group: null,
          },
          {
            key: SAUSAGE,
            quantity: 1.5,
            unit: 'kg',
            name: 'biała kiełbasa',
            note: 'surowa',
            group: null,
          },
        ],
        steps: [
          {
            text: 'Kiełbasę zalej wodą.',
            timerSeconds: 1200,
            timerLabel: 'gotowanie kiełbasy',
            ingredientKeys: [SAUSAGE],
          },
          {
            text: 'Wlej zakwas.',
            timerSeconds: null,
            timerLabel: null,
            ingredientKeys: [SOUR, SAUSAGE],
          },
        ],
      },
    })
  })

  it('shows quantities with the decimal separator and timers as mm:ss', () => {
    const state = toFormState(recipe())

    expect(state.ingredients[1]?.quantity).toBe('1,5')
    expect(state.steps[0]?.timer).toBe('20:00')
    expect(toFormState(recipe(), '.').ingredients[1]?.quantity).toBe('1.5')
  })

  it('trims text, turns empty fields into null and reads typed quantities and timers', () => {
    const state = toFormState(recipe())
    state.summary = '   '
    state.ingredients[0]!.quantity = ''
    state.ingredients[0]!.unit = ' '
    state.steps[1]!.timer = '5'
    state.steps[1]!.timerLabel = '  '
    state.cover = null
    state.categoryId = undefined

    const update = toRecipeUpdate(state, 1)

    expect(update.summary).toBeNull()
    expect(update.categoryId).toBeNull()
    expect(update.coverImageId).toBeNull()
    expect(update.recipe.ingredients[0]).toMatchObject({ quantity: null, unit: null })
    expect(update.recipe.steps[1]).toMatchObject({ timerSeconds: 300, timerLabel: null })
  })

  it('reads quantities with a comma or a dot', () => {
    expect(parseQuantity('1,5')).toBe(1.5)
    expect(parseQuantity('0.25')).toBe(0.25)
    expect(parseQuantity('')).toBeNull()
    expect(parseQuantity('0')).toBeUndefined()
    expect(parseQuantity('pół')).toBeUndefined()
  })
})

describe('ingredient keys', () => {
  it('gives a new ingredient its own key, which a step can use before the first save', () => {
    const state = toFormState(recipe())
    const added = emptyIngredient()
    added.name = 'jajka'
    state.ingredients.push(added)
    const step = emptyStep()
    step.text = 'Ugotuj jajka.'
    step.ingredientKeys = [added.key]
    state.steps.push(step)

    const update = toRecipeUpdate(state, 1)

    expect(added.key).toMatch(/^[0-9a-f-]{36}$/)
    expect(added.key).not.toBe(emptyIngredient().key)
    expect(update.recipe.ingredients[2]?.key).toBe(added.key)
    expect(update.recipe.steps[2]?.ingredientKeys).toEqual([added.key])
  })

  it('keeps the keys when ingredients change order', () => {
    const state = toFormState(recipe())

    moveItem(state.ingredients, 1, 0)

    const update = toRecipeUpdate(state, 1)
    expect(update.recipe.ingredients.map((i) => i.key)).toEqual([SAUSAGE, SOUR])
    expect(update.recipe.steps[1]?.ingredientKeys).toEqual([SOUR, SAUSAGE])
  })

  it('removes a removed ingredient from every step at once', () => {
    const state = toFormState(recipe())

    removeIngredient(state, 1)

    expect(state.ingredients.map((i) => i.key)).toEqual([SOUR])
    expect(state.steps.map((s) => s.ingredientKeys)).toEqual([[], [SOUR]])
  })

  it('moves only within the list', () => {
    const list = ['a', 'b', 'c']
    moveItem(list, 0, 2)
    expect(list).toEqual(['b', 'c', 'a'])
    moveItem(list, 0, 5)
    expect(list).toEqual(['b', 'c', 'a'])
  })
})

describe('publication readiness and API field names', () => {
  it('lists what the API will ask for before publishing', () => {
    const state = toFormState(recipe())
    expect(missingForPublication(state)).toEqual([])

    state.summary = ''
    state.categoryId = undefined
    state.coverAltText = ' '
    state.steps = []
    expect(missingForPublication(state)).toEqual(['summary', 'categoryId', 'steps', 'coverAltText'])

    state.cover = null
    expect(missingForPublication(state)).toContain('cover')
  })

  it.each([
    ['summary', 'summary'],
    ['categoryId', 'categoryId'],
    ['recipe.servings', 'servings'],
    ['recipe.Ingredients[0].Name', 'ingredients.0.name'],
    ['recipe.steps[2].timerSeconds', 'steps.2.timer'],
    ['recipe.coverImage', 'cover'],
    ['coverImageId', 'cover'],
    ['Title', 'title'],
  ])('maps %s to %s', (api, field) => {
    expect(formFieldName(api)).toBe(field)
  })
})
