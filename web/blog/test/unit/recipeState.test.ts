import { describe, expect, it } from 'vitest'
import {
  FINISHED_TIMER_KEEP_MS,
  elapsedShare,
  formatDuration,
  parseRecipeState,
  remainingMs,
  startTimer,
} from '~/utils/recipeState'

const NOW = 1_800_000_000_000

describe('saved recipe state', () => {
  it('restores servings, step and timers', () => {
    const timer = startTimer(1, 'Wywar', 600, NOW - 1000)
    const state = parseRecipeState(
      JSON.stringify({ servings: 6, step: 2, timers: [timer] }),
      4,
      6,
      NOW,
    )
    expect(state).toEqual({ servings: 6, step: 2, timers: [timer] })
  })

  it('repairs or drops anything out of range', () => {
    const old = startTimer(0, 'Stary', 60, NOW - FINISHED_TIMER_KEEP_MS - 120_000)
    const state = parseRecipeState(
      JSON.stringify({
        servings: 99,
        step: 40,
        timers: [old, { step: 9, label: 'x', durationMs: 1, endsAt: NOW }, 'junk'],
      }),
      4,
      6,
      NOW,
    )
    expect(state).toEqual({ servings: 12, step: 5, timers: [] })
  })

  it('ignores what is not JSON', () => {
    expect(parseRecipeState('{', 4, 6, NOW)).toBeNull()
    expect(parseRecipeState(null, 4, 6, NOW)).toBeNull()
  })
})

describe('timers', () => {
  it('count from the end time', () => {
    const timer = startTimer(0, 'Ziemniaki', 900, NOW)
    expect(remainingMs(timer, NOW + 60_000)).toBe(840_000)
    expect(elapsedShare(timer, NOW + 450_000)).toBe(0.5)
    expect(remainingMs(timer, NOW + 2_000_000)).toBe(0)
    expect(elapsedShare(timer, NOW + 2_000_000)).toBe(1)
  })

  it('shows minutes and seconds, hours when needed', () => {
    expect(formatDuration(760_000)).toBe('12:40')
    expect(formatDuration(900_000)).toBe('15:00')
    expect(formatDuration(3_900_000)).toBe('1:05:00')
    expect(formatDuration(400)).toBe('0:01')
  })
})
