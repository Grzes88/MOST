import { describe, expect, it } from 'vitest'
import { TILE_COLORS, initials, tileColor } from '~/utils/initials'

describe('initials', () => {
  it.each([
    ['Moja Kuchnia', 'MK'],
    ['Piekarnia u Ani', 'PU'],
    ['Warsztat „Szprycha”', 'WS'],
    ['Szprycha', 'SZ'],
    ['Demo: Kawiarnia Przykład', 'DK'],
    ['łódź', 'ŁÓ'],
    ['', ''],
  ])('%s → %s', (name, expected) => {
    expect(initials(name)).toBe(expected)
  })
})

describe('tileColor', () => {
  it('gives the same name the same color from the palette', () => {
    expect(tileColor('moja-kuchnia')).toBe(tileColor('moja-kuchnia'))
    expect(TILE_COLORS).toContain(tileColor('piekarnia'))
  })
})
