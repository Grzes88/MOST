import { describe, expect, it } from 'vitest'
import { apiUrl, normalizeBaseUrl } from '~/utils/api/baseUrl'

describe('normalizeBaseUrl', () => {
  it('keeps relative paths when the variable is unset or empty', () => {
    expect(normalizeBaseUrl(undefined)).toBe('')
    expect(normalizeBaseUrl('')).toBe('')
    expect(normalizeBaseUrl('   ')).toBe('')
  })

  it('removes trailing slashes and whitespace', () => {
    expect(normalizeBaseUrl('https://api.goodpages.eu')).toBe('https://api.goodpages.eu')
    expect(normalizeBaseUrl(' https://api.goodpages.eu/ ')).toBe('https://api.goodpages.eu')
    expect(normalizeBaseUrl('https://api.goodpages.eu//')).toBe('https://api.goodpages.eu')
  })
})

describe('apiUrl', () => {
  it('returns the path unchanged without a base address', () => {
    expect(apiUrl('', '/api/account/me')).toBe('/api/account/me')
  })

  it('prefixes the path with the base address', () => {
    expect(apiUrl('https://api.goodpages.eu', '/api/account/me')).toBe(
      'https://api.goodpages.eu/api/account/me',
    )
  })
})
