import { describe, expect, it } from 'vitest'
import { slugify } from '~/utils/slug'

describe('slugify', () => {
  it.each([
    ['Moja Kuchnia', 'moja-kuchnia'],
    ['Moja Kuchnia – Łódź', 'moja-kuchnia-lodz'],
    ['Zażółć gęślą jaźń', 'zazolc-gesla-jazn'],
    ['  Café  Crème  ', 'cafe-creme'],
    ['Kwiaty & Co. 2026', 'kwiaty-co-2026'],
    ['---', ''],
  ])('%s → %s', (name, slug) => {
    expect(slugify(name)).toBe(slug)
  })

  it('keeps at most 80 characters without a trailing hyphen', () => {
    const slug = slugify(`${'a'.repeat(79)} b`)

    expect(slug.length).toBeLessThanOrEqual(80)
    expect(slug.endsWith('-')).toBe(false)
  })
})
