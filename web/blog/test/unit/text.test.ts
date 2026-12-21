import { describe, expect, it } from 'vitest'
import { tagSlug } from '~~/lib/blog/text'

describe('text', () => {
  it('makes address slugs of tags', () => {
    expect(tagSlug('na zakwasie')).toBe('na-zakwasie')
    expect(tagSlug('Kuchnia polska!')).toBe('kuchnia-polska')
    expect(tagSlug('Święta 2026')).toBe('swieta-2026')
    expect(tagSlug('!!!')).toBe('')
  })
})
