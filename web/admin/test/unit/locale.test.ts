import { describe, expect, it } from 'vitest'
import { pickLocale } from '~/utils/locale'

describe('pickLocale', () => {
  it('keeps the saved choice', () => {
    expect(pickLocale('en', ['pl-PL'])).toBe('en')
  })

  it('ignores an unsupported saved value', () => {
    expect(pickLocale('de', ['pl-PL'])).toBe('pl')
  })

  it('takes the first supported browser language, exact or by its base', () => {
    expect(pickLocale(null, ['de-DE', 'pl-PL', 'en'])).toBe('pl')
    expect(pickLocale(null, ['EN-gb'])).toBe('en')
  })

  it('falls back to English', () => {
    expect(pickLocale(null, ['de-DE', 'fr'])).toBe('en')
    expect(pickLocale(null, [])).toBe('en')
  })
})
