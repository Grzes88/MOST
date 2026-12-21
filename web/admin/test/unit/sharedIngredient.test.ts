import { describe, expect, it } from 'vitest'
import { formatAmount, formatQuantity, ingredientLine } from '../../../shared/recipe/ingredient'

// The ingredient line shared by the panel (ingredients of a step) and the blog (list, cooking mode, JSON-LD).
describe('shared ingredient line', () => {
  it('formats with a Polish comma, two decimals below 10, whole numbers from 10', () => {
    expect(formatQuantity(0.5)).toBe('0,5')
    expect(formatQuantity(1.333)).toBe('1,33')
    expect(formatQuantity(187.5)).toBe('188')
    expect(formatQuantity(1000)).toBe('1000')
    expect(formatQuantity(1.5, 'en')).toBe('1.5')
  })

  it('joins number and unit with a non-breaking space', () => {
    expect(formatAmount(500, 'ml')).toBe('500\u00a0ml')
    expect(formatAmount(2, null)).toBe('2')
    expect(formatAmount(null, 'szczypta')).toBe('szczypta')
    expect(formatAmount(null, null)).toBe('')
  })

  it('puts the amount before the name, the name alone without a quantity', () => {
    expect(ingredientLine({ quantity: 300, unit: 'g', name: 'ser żółty' })).toBe(
      '300\u00a0g ser żółty',
    )
    expect(ingredientLine({ quantity: 2, unit: null, name: 'jajka' })).toBe('2 jajka')
    expect(ingredientLine({ quantity: null, unit: null, name: 'pieprz' })).toBe('pieprz')
    expect(ingredientLine({ quantity: 0.5, unit: 'l', name: 'mleko' }, 'en')).toBe(
      '0.5\u00a0l mleko',
    )
  })
})
