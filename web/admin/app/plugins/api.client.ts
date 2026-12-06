import { normalizeBaseUrl } from '~/utils/api/baseUrl'
import { createApiClient, type ApiClient } from '~/utils/api/client'
import { SessionManager } from '~/utils/api/session'

/**
 * The one API client of the panel. The session (access token in memory, refresh token in the HttpOnly cookie)
 * behaves as before the move to Nuxt; only the wiring is new. Components and stores get it through useApi().
 */
export default defineNuxtPlugin({
  name: 'most-api',
  dependsOn: ['i18n:plugin'],
  setup(nuxtApp): { provide: { api: ApiClient } } {
    const config = useRuntimeConfig()
    const locale: Ref<string> = nuxtApp.$i18n.locale

    const session = new SessionManager({
      fetch: (input, init) => fetch(input, init),
      baseUrl: normalizeBaseUrl(config.public.apiBase),
      locks:
        typeof navigator !== 'undefined' && navigator.locks
          ? { request: (name, callback) => navigator.locks.request(name, () => callback()) }
          : undefined,
      channel:
        typeof BroadcastChannel === 'undefined' ? undefined : new BroadcastChannel('most-session'),
      language: (): string => locale.value,
      now: () => Date.now(),
      setTimer: (callback, delayMs) => window.setTimeout(callback, delayMs),
      clearTimer: (timer) => window.clearTimeout(timer as number),
    })

    return { provide: { api: createApiClient(session) } }
  },
})
