// Pure logic of the saved recipe state and of the cooking timers. Timers count from their end time (not by ticking),
// so they stay right after the tab sleeps, the phone locks or the page is reopened. Tests: test/unit/recipeState.test.ts.
import { clampServings } from '~~/lib/blog/quantity'

export interface RecipeTimer {
  /** Index of the step that started it. */
  step: number
  label: string
  durationMs: number
  /** Epoch milliseconds when it rings. */
  endsAt: number
}

export interface RecipeState {
  servings: number
  step: number
  timers: RecipeTimer[]
}

/** A finished timer stays on screen ("Gotowe!") this long; then it is forgotten. */
export const FINISHED_TIMER_KEEP_MS = 60 * 60 * 1000

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null

function parseTimer(value: unknown, stepCount: number, now: number): RecipeTimer | null {
  if (!isRecord(value)) return null
  const { step, label, durationMs, endsAt } = value
  if (
    !Number.isInteger(step) ||
    (step as number) < 0 ||
    (step as number) >= stepCount ||
    typeof label !== 'string' ||
    typeof durationMs !== 'number' ||
    !(durationMs > 0) ||
    typeof endsAt !== 'number' ||
    !Number.isFinite(endsAt) ||
    endsAt + FINISHED_TIMER_KEEP_MS < now
  ) {
    return null
  }
  return { step: step as number, label: label.slice(0, 200), durationMs, endsAt }
}

/** The saved state of a recipe, checked field by field; null when there is nothing usable. */
export function parseRecipeState(
  saved: string | null,
  baseServings: number | null,
  stepCount: number,
  now: number,
): RecipeState | null {
  if (!saved) return null
  let value: unknown
  try {
    value = JSON.parse(saved)
  } catch {
    return null
  }
  if (!isRecord(value)) return null
  const step = Number.isInteger(value.step)
    ? Math.min(Math.max(0, value.step as number), Math.max(0, stepCount - 1))
    : 0
  const timers = Array.isArray(value.timers)
    ? value.timers
        .map((timer) => parseTimer(timer, stepCount, now))
        .filter((timer): timer is RecipeTimer => timer !== null)
    : []
  return { servings: clampServings(value.servings, baseServings), step, timers }
}

export function startTimer(step: number, label: string, seconds: number, now: number): RecipeTimer {
  return { step, label, durationMs: seconds * 1000, endsAt: now + seconds * 1000 }
}

export function remainingMs(timer: RecipeTimer, now: number): number {
  return Math.max(0, timer.endsAt - now)
}

/** Share of the time already gone, 0…1 (the progress ring). */
export function elapsedShare(timer: RecipeTimer, now: number): number {
  return Math.min(1, Math.max(0, 1 - remainingMs(timer, now) / timer.durationMs))
}

/** `12:40`, `1:05:00`: what is left, rounded up to whole seconds. */
export function formatDuration(ms: number): string {
  const total = Math.ceil(ms / 1000)
  const hours = Math.floor(total / 3600)
  const minutes = Math.floor((total % 3600) / 60)
  const seconds = total % 60
  const pad = (value: number) => String(value).padStart(2, '0')
  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(seconds)}` : `${minutes}:${pad(seconds)}`
}

/** A photo of a step ("Tak ma wyglądać"); the Delivery API does not send any yet. */
export interface StepPhoto {
  src: string
  alt: string
  caption: string | null
}
