import { describe, expect, it } from 'vitest'
import {
  filterPickerItems,
  ingredientLabel,
  ingredientPickerItem,
  limitPickerItems,
} from '../../layers/content/app/utils/ingredientPicker'
import type { IngredientRow } from '../../layers/content/app/utils/recipeForm'

const row = (overrides: Partial<IngredientRow>): IngredientRow => ({
  key: 'k',
  quantity: '',
  unit: '',
  name: '',
  note: '',
  group: '',
  ...overrides,
})

describe('ingredient picker', () => {
  it('labels an ingredient as the blog does', () => {
    expect(ingredientLabel(row({ quantity: '300', unit: 'g', name: 'ser żółty' }))).toBe(
      '300\u00a0g ser żółty',
    )
    expect(ingredientLabel(row({ quantity: '1.5', unit: 'kg', name: 'mąka' }))).toBe(
      '1,5\u00a0kg mąka',
    )
    expect(ingredientLabel(row({ quantity: '0,333', name: 'cytryny' }))).toBe('0,33 cytryny')
    expect(ingredientLabel(row({ quantity: '1,5', unit: 'kg', name: 'mąka' }), 'en')).toBe(
      '1.5\u00a0kg mąka',
    )
    expect(ingredientLabel(row({ name: ' pieprz ' }))).toBe('pieprz')
    expect(ingredientLabel(row({ unit: 'szczypta', name: 'sól' }))).toBe('szczypta sól')
  })

  it('shows a quantity that is not a number yet as typed', () => {
    expect(ingredientLabel(row({ quantity: '1,', unit: 'l', name: 'mleko' }))).toBe('1, l mleko')
  })

  it('searches by name and note, and shows the note under the label', () => {
    const items = [
      ingredientPickerItem(
        row({ key: 'a', quantity: '300', unit: 'g', name: 'ser żółty', note: 'tarty' }),
      ),
      ingredientPickerItem(row({ key: 'b', quantity: '1', unit: 'g', name: 'gałka muszkatołowa' })),
    ]
    expect(items[0]).toMatchObject({ value: 'a', description: 'tarty' })
    expect(items[1]!.description).toBeUndefined()
    expect(filterPickerItems(items, 'galka').map((i) => i.value)).toEqual(['b'])
    expect(filterPickerItems(items, 'tarty').map((i) => i.value)).toEqual(['a'])
    // The quantity and the unit are not searched.
    expect(filterPickerItems(items, '300')).toEqual([])
    expect(filterPickerItems(items, '')).toEqual(items)
  })

  it('disables the items not picked yet once the limit is reached', () => {
    const items = ['a', 'b', 'c'].map((key) => ingredientPickerItem(row({ key, name: key })))
    expect(limitPickerItems(items, ['a'], 2)).toBe(items)
    expect(limitPickerItems(items, ['a', 'b'], undefined)).toBe(items)
    expect(limitPickerItems(items, ['a', 'b'], 2).map((i) => i.disabled ?? false)).toEqual([
      false,
      false,
      true,
    ])
  })
})
