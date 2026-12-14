import { describe, expect, it } from 'vitest'
import { foldText, tagSlug } from '~~/lib/blog/text'

describe('text', () => {
  it('folds Polish letters, case and spaces', () => {
    expect(foldText('  Żurek   ŁÓDZKI ąćęńśźż ')).toBe('zurek lodzki acenszz')
  })

  it('makes address slugs of tags', () => {
    expect(tagSlug('na zakwasie')).toBe('na-zakwasie')
    expect(tagSlug('Kuchnia polska!')).toBe('kuchnia-polska')
    expect(tagSlug('Święta 2026')).toBe('swieta-2026')
    expect(tagSlug('!!!')).toBe('')
  })
})
