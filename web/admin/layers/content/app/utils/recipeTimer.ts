/** Step timer limits, as in the API (RecipeStep.TimerMaxSeconds). */
export const TIMER_MIN_SECONDS = 1
export const TIMER_MAX_SECONDS = 86_400

/**
 * Seconds of a step timer typed in the panel: `20` (minutes), `mm:ss` or `hh:mm:ss`.
 * Empty → null (no timer); anything else that is not a valid duration → undefined.
 */
export function parseTimer(text: string): number | null | undefined {
  const value = text.trim()
  if (value === '') {
    return null
  }
  if (!/^\d{1,4}(:\d{1,2}){0,2}$/.test(value)) {
    return undefined
  }
  const parts = value.split(':').map(Number)
  let seconds: number
  if (parts.length === 1) {
    seconds = (parts[0] ?? 0) * 60
  } else {
    // The last part is seconds and the one before it minutes; both below 60 when something precedes them.
    const [a = 0, b = 0, c = 0] = parts
    if (parts.length === 2) {
      if (b >= 60) return undefined
      seconds = a * 60 + b
    } else {
      if (b >= 60 || c >= 60) return undefined
      seconds = a * 3600 + b * 60 + c
    }
  }
  return seconds >= TIMER_MIN_SECONDS && seconds <= TIMER_MAX_SECONDS ? seconds : undefined
}

/** True for an empty field or a valid timer. */
export function isTimerText(text: string): boolean {
  return parseTimer(text) !== undefined
}

/** `mm:ss` below an hour (`20:00`, `05:30`), `h:mm:ss` from an hour up (`1:30:00`); empty for no timer. */
export function formatTimer(seconds: number | null): string {
  if (seconds === null || seconds <= 0) {
    return ''
  }
  const pad = (n: number) => String(n).padStart(2, '0')
  const hours = Math.floor(seconds / 3600)
  const minutes = Math.floor((seconds % 3600) / 60)
  const rest = seconds % 60
  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(rest)}` : `${pad(minutes)}:${pad(rest)}`
}
