/**
 * Publication date in the browser's time zone: the panel shows and edits local date and time
 * (`<input type="datetime-local">`, `YYYY-MM-DDTHH:mm`) and sends a UTC instant to the API.
 */

const pad = (n: number) => String(n).padStart(2, '0')

/** UTC instant from the API → local `YYYY-MM-DDTHH:mm`; empty for none. */
export function toLocalDateTimeInput(iso: string | null): string {
  if (!iso) {
    return ''
  }
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) {
    return ''
  }
  return (
    `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}` +
    `T${pad(date.getHours())}:${pad(date.getMinutes())}`
  )
}

/** Local `YYYY-MM-DDTHH:mm` → UTC ISO string for the API; null for an empty or invalid value. */
export function fromLocalDateTimeInput(value: string): string | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})$/.exec(value.trim())
  if (!match) {
    return null
  }
  const [, y, mo, d, h, mi] = match.map(Number) as [number, number, number, number, number, number]
  const date = new Date(y, mo - 1, d, h, mi)
  return Number.isNaN(date.getTime()) ? null : date.toISOString()
}

/** True when the local value is a moment after `now`, i.e. publishing then schedules the recipe. */
export function isFutureLocalDateTime(value: string, now: Date = new Date()): boolean {
  const iso = fromLocalDateTimeInput(value)
  return iso !== null && new Date(iso).getTime() > now.getTime()
}
