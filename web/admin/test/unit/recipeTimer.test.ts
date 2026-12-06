import { describe, expect, it } from 'vitest'
import { formatTimer, isTimerText, parseTimer } from '../../layers/content/app/utils/recipeTimer'

describe('parseTimer', () => {
  it.each([
    ['20', 1200],
    [' 5 ', 300],
    ['20:00', 1200],
    ['05:30', 330],
    ['0:45', 45],
    ['1:30:00', 5400],
    ['24:00:00', 86_400],
    ['90', 5400],
  ])('reads %s as %i seconds', (text, seconds) => {
    expect(parseTimer(text)).toBe(seconds)
  })

  it('treats an empty field as no timer', () => {
    expect(parseTimer('')).toBeNull()
    expect(parseTimer('   ')).toBeNull()
    expect(isTimerText('')).toBe(true)
  })

  it.each(['abc', '0', '00:00', '5:75', '1:60:00', '24:00:01', '1:2:3:4', '-5', '1,5', '20 min'])(
    'rejects %s',
    (text) => {
      expect(parseTimer(text)).toBeUndefined()
      expect(isTimerText(text)).toBe(false)
    },
  )
})

describe('formatTimer', () => {
  it('writes minutes and seconds below an hour and hours above', () => {
    expect(formatTimer(1200)).toBe('20:00')
    expect(formatTimer(330)).toBe('05:30')
    expect(formatTimer(5400)).toBe('1:30:00')
    expect(formatTimer(null)).toBe('')
  })

  it('reads back what it writes', () => {
    for (const seconds of [1, 59, 60, 1200, 3599, 3600, 5432, 86_400]) {
      expect(parseTimer(formatTimer(seconds))).toBe(seconds)
    }
  })
})
