import { describe, expect, it } from 'vitest'
import { polishPluralRule } from '~/utils/plural'

describe('polishPluralRule', () => {
  it.each([
    [1, 0],
    [2, 1],
    [3, 1],
    [4, 1],
    [5, 2],
    [11, 2],
    [12, 2],
    [14, 2],
    [21, 2],
    [22, 1],
    [24, 1],
    [25, 2],
    [112, 2],
    [122, 1],
    [0, 2],
  ])('%i → form %i of three', (count, form) => {
    expect(polishPluralRule(count, 3)).toBe(form)
  })

  it('uses the first form for one and the second for anything else with two forms', () => {
    expect(polishPluralRule(1, 2)).toBe(0)
    expect(polishPluralRule(2, 2)).toBe(1)
    expect(polishPluralRule(5, 2)).toBe(1)
  })
})
