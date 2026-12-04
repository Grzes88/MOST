import { currentLocale } from '@/i18n'
import { normalizeBaseUrl } from './baseUrl'
import { SessionManager } from './session'

/** The browser session: access token in memory, refresh token in the HttpOnly cookie. */
export const session = new SessionManager({
  fetch: (input, init) => fetch(input, init),
  baseUrl: normalizeBaseUrl(import.meta.env.VITE_API_BASE_URL),
  locks:
    typeof navigator !== 'undefined' && navigator.locks
      ? { request: (name, callback) => navigator.locks.request(name, () => callback()) }
      : undefined,
  channel:
    typeof BroadcastChannel === 'undefined' ? undefined : new BroadcastChannel('most-session'),
  language: currentLocale,
  now: () => Date.now(),
  setTimer: (callback, delayMs) => window.setTimeout(callback, delayMs),
  clearTimer: (timer) => window.clearTimeout(timer as number),
})

function withBody(method: string, body: unknown): RequestInit {
  return body === undefined ? { method } : { method, body: JSON.stringify(body) }
}

export const api = {
  get: <T>(path: string) => session.request<T>(path),
  post: <T>(path: string, body?: unknown) => session.request<T>(path, withBody('POST', body)),
  put: <T>(path: string, body?: unknown) => session.request<T>(path, withBody('PUT', body)),
  delete: <T>(path: string) => session.request<T>(path, { method: 'DELETE' }),
}
