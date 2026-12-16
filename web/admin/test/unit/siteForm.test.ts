import { describe, expect, it } from 'vitest'
import {
  contrastWithWhite,
  hasEnoughContrast,
  isValidSocialLink,
  siteFieldName,
  siteSchema,
  toSiteFormState,
  toSiteUpdate,
} from '../../layers/workspaces/app/utils/siteForm'

const t = (key: string) => key

describe('siteForm', () => {
  it('computes the WCAG contrast with white as the API does', () => {
    expect(contrastWithWhite('#000000')).toBeCloseTo(21, 1)
    expect(contrastWithWhite('#C2410C')).toBeCloseTo(5.18, 1)
    expect(hasEnoughContrast('#767676')).toBe(true)
    expect(hasEnoughContrast('#777777')).toBe(false)
    expect(hasEnoughContrast('C2410C')).toBe(false)
  })

  it.each([
    ['youTube', 'https://www.youtube.com/@rondelek', true],
    ['youTube', 'https://youtu.be/abc', true],
    ['youTube', 'http://youtube.com/@rondelek', false],
    ['youTube', 'https://youtube.com.evil.test/x', false],
    ['youTube', 'https://user@youtube.com/x', false],
    ['youTube', 'https://youtube.com:8443/x', false],
    ['instagram', 'javascript:alert(1)', false],
    ['pinterest', 'https://pl.pinterest.com/rondelek', true],
  ] as const)('%s link %s is %s', (platform, url, valid) => {
    expect(isValidSocialLink(platform, url)).toBe(valid)
  })

  it('maps the API to the form and back: empty texts are null, Markdown keeps its line breaks', () => {
    const state = toSiteFormState({
      displayName: 'Rondelek',
      tagline: null,
      accentColor: '#c2410c',
      contactEmail: null,
      socialLinks: {
        youTube: null,
        instagram: 'https://instagram.com/r',
        facebook: null,
        tikTok: null,
        pinterest: null,
      },
      about: '  **a**\n\nb  ',
      privacyPolicy: '   ',
      domain: 'rondelek.goodpages.eu',
    })

    expect(state.tagline).toBe('')
    expect(toSiteUpdate(state)).toEqual({
      displayName: 'Rondelek',
      tagline: null,
      accentColor: '#C2410C',
      contactEmail: null,
      socialLinks: {
        youTube: null,
        instagram: 'https://instagram.com/r',
        facebook: null,
        tikTok: null,
        pinterest: null,
      },
      about: '  **a**\n\nb  ',
      privacyPolicy: null,
    })
  })

  it('validates with the limits of the API', () => {
    const schema = siteSchema(t)
    const base = toSiteFormState({
      displayName: 'Rondelek',
      tagline: null,
      accentColor: '#C2410C',
      contactEmail: null,
      socialLinks: {
        youTube: null,
        instagram: null,
        facebook: null,
        tikTok: null,
        pinterest: null,
      },
      about: null,
      privacyPolicy: null,
      domain: null,
    })

    expect(schema.safeParse(base).success).toBe(true)
    expect(schema.safeParse({ ...base, about: 'a'.repeat(20_000) }).success).toBe(true)
    expect(schema.safeParse({ ...base, about: 'a'.repeat(20_001) }).success).toBe(false)
    expect(schema.safeParse({ ...base, privacyPolicy: 'a'.repeat(40_001) }).success).toBe(false)
    expect(schema.safeParse({ ...base, displayName: 'a'.repeat(81) }).success).toBe(false)
    expect(schema.safeParse({ ...base, tagline: 'a'.repeat(161) }).success).toBe(false)
    expect(schema.safeParse({ ...base, contactEmail: 'nie-email' }).success).toBe(false)
  })

  it('maps API field names of social links to the form', () => {
    expect(siteFieldName('socialLinks.YouTube')).toBe('socialLinks.youTube')
    expect(siteFieldName('socialLinks.TikTok')).toBe('socialLinks.tikTok')
    expect(siteFieldName('about')).toBe('about')
  })
})
