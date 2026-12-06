import { describe, expect, it } from 'vitest'
import { DEFAULT_TARGET, safeRedirect } from '~/utils/redirect'

describe('safeRedirect', () => {
  it.each(['/', '/w/123/members', '/operator/workspaces?search=kuchnia', '/w/1#top'])(
    'keeps the internal path %s',
    (target) => {
      expect(safeRedirect(target)).toBe(target)
    },
  )

  it.each([
    '//evil.example',
    '//evil.example/path',
    '/\\evil.example',
    'https://evil.example',
    'javascript:alert(1)',
    'w/123',
    '',
    undefined,
    null,
    ['/w/1'],
    42,
  ])('sends %s to the start page', (target) => {
    expect(safeRedirect(target)).toBe(DEFAULT_TARGET)
  })
})
