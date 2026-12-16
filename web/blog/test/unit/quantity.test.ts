import { describe, expect, it } from 'vitest'
import {
  clampServings,
  formatAmount,
  formatQuantity,
  maxServings,
  scaleQuantity,
} from '~~/lib/blog/quantity'

describe('servings', () => {
  it('allows 1–12 servings, more when the recipe itself is for more', () => {
    expect(maxServings(4)).toBe(12)
    expect(maxServings(null)).toBe(12)
    expect(maxServings(16)).toBe(16)
  })

  it('keeps a picked number within the range and falls back to the base', () => {
    expect(clampServings(0, 4)).toBe(1)
    expect(clampServings(20, 4)).toBe(12)
    expect(clampServings(6, 4)).toBe(6)
    expect(clampServings('x', 4)).toBe(4)
    expect(clampServings(2.5, 4)).toBe(4)
    expect(clampServings(undefined, null)).toBe(1)
  })
})

describe('quantities', () => {
  it('scales from the base servings and leaves "to taste" alone', () => {
    expect(scaleQuantity(500, 4, 6)).toBe(750)
    expect(scaleQuantity(1, 4, 2)).toBe(0.5)
    expect(scaleQuantity(null, 4, 8)).toBeNull()
    expect(scaleQuantity(3, null, 8)).toBe(3)
  })

  it('formats with a Polish comma, two decimals below 10, whole numbers from 10', () => {
    expect(formatQuantity(0.5)).toBe('0,5')
    expect(formatQuantity(1.333)).toBe('1,33')
    expect(formatQuantity(187.5)).toBe('188')
    expect(formatQuantity(1000)).toBe('1000')
  })

  it('joins number and unit with a non-breaking space', () => {
    expect(formatAmount(500, 'ml')).toBe('500 ml')
    expect(formatAmount(2, null)).toBe('2')
    expect(formatAmount(null, null)).toBe('')
  })
})
