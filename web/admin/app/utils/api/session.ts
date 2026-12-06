import { apiUrl } from './baseUrl'
import { toApiError } from './errors'

/** Response of sign-in and refresh. The refresh token is only in the HttpOnly cookie, never here. */
export interface AccessTokenResponse {
  accessToken: string
  expiresAt: string
}

export type SessionEvent = 'signed-in' | 'signed-out' | 'expired'

/** The browser APIs the session uses; injected so tests can replace them. */
export interface SessionDeps {
  fetch: typeof fetch
  /** API address without a trailing slash; empty or unset: relative paths (same origin). */
  baseUrl?: string | undefined
  /** `navigator.locks`; without it (old browsers) refreshes are only coordinated within this tab. */
  locks?: { request<T>(name: string, callback: () => Promise<T>): Promise<T> } | undefined
  /** A BroadcastChannel to tell other tabs about sign-out. */
  channel?: SessionChannel | undefined
  language: () => string
  now: () => number
  setTimer: (callback: () => void, delayMs: number) => unknown
  clearTimer: (timer: unknown) => void
}

export interface SessionChannel {
  postMessage(message: unknown): void
  addEventListener(type: 'message', listener: (event: MessageEvent) => void): void
}

export const REFRESH_LOCK = 'most-session-refresh'
/** Refresh this long before the access token expires. */
export const REFRESH_AHEAD_MS = 60_000
/** After a temporary refresh failure (429, 5xx, network), try again after this long. */
export const REFRESH_RETRY_MS = 30_000

const AUTH_PATHS = ['/api/account/sign-in', '/api/account/refresh']
const SIGNED_OUT_MESSAGE = 'most-signed-out'

/**
 * Holds the access token in memory only and keeps it fresh:
 * - concurrent 401s wait for one refresh (one shared promise), then repeat their request;
 * - tabs refresh one at a time (Web Locks), so rotating refresh tokens never race;
 * - the token is refreshed ahead of its expiry;
 * - signing out in one tab signs out the others (BroadcastChannel).
 */
export class SessionManager {
  private token: string | null = null
  private expiresAt = 0
  private refreshing: Promise<boolean> | null = null
  private timer: unknown = null
  private readonly listeners = new Set<(event: SessionEvent) => void>()

  constructor(private readonly deps: SessionDeps) {
    deps.channel?.addEventListener('message', (event) => {
      if (event.data === SIGNED_OUT_MESSAGE) {
        this.end('signed-out')
      }
    })
  }

  get isSignedIn(): boolean {
    return this.token !== null
  }

  onChange(listener: (event: SessionEvent) => void): () => void {
    this.listeners.add(listener)
    return () => this.listeners.delete(listener)
  }

  async signIn(email: string, password: string): Promise<void> {
    const response = await this.call('/api/account/sign-in', {
      method: 'POST',
      headers: this.headers({ 'Content-Type': 'application/json' }),
      body: JSON.stringify({ email, password }),
    })
    if (!response.ok) {
      throw await toApiError(response)
    }
    this.accept((await response.json()) as AccessTokenResponse)
    this.emit('signed-in')
  }

  /** After a page load: the refresh cookie brings the session back without signing in again. */
  restore(): Promise<boolean> {
    return this.refresh()
  }

  /** One refresh at a time: callers that arrive while one is running get the same promise. */
  refresh(): Promise<boolean> {
    if (!this.refreshing) {
      this.refreshing = this.exclusive(() => this.refreshNow()).finally(() => {
        this.refreshing = null
      })
    }
    return this.refreshing
  }

  /**
   * Takes over an access token that another API call issued for this session, e.g. the password change, which
   * rotates the refresh cookie and returns a new access token.
   */
  adopt(token: AccessTokenResponse): void {
    const wasSignedIn = this.isSignedIn
    this.accept(token)
    if (!wasSignedIn) {
      this.emit('signed-in')
    }
  }

  async signOut(): Promise<void> {
    if (this.token) {
      try {
        await this.call('/api/account/sign-out', {
          method: 'POST',
          headers: this.headers({ Authorization: `Bearer ${this.token}` }),
        })
      } catch {
        // Signing out locally still matters when the API is unreachable.
      }
    }
    this.end('signed-out')
    this.deps.channel?.postMessage(SIGNED_OUT_MESSAGE)
  }

  /** Calls the API with the access token; a 401 triggers one refresh and one repeat of the request. */
  async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const sentToken = this.token
    let response = await this.send(path, init, sentToken)

    if (response.status === 401 && !AUTH_PATHS.includes(path)) {
      // Another request may already have refreshed; then just repeat with the new token.
      const renewed = this.token !== null && this.token !== sentToken ? true : await this.refresh()
      if (!renewed) {
        throw await toApiError(response)
      }
      response = await this.send(path, init, this.token)
      if (response.status === 401) {
        this.end('expired')
      }
    }

    if (!response.ok) {
      throw await toApiError(response)
    }
    if (response.status === 204) {
      return undefined as T
    }
    return (await response.json()) as T
  }

  /**
   * Only 401 means the refresh token is no longer valid and ends the session. A temporary failure
   * (429, 5xx, network) keeps the session, fails the waiting requests and tries again later.
   */
  private async refreshNow(): Promise<boolean> {
    let response: Response
    try {
      response = await this.call('/api/account/refresh', {
        method: 'POST',
        headers: this.headers(),
      })
    } catch (error) {
      this.retryLater()
      throw error
    }
    if (response.status === 401) {
      this.end('expired')
      return false
    }
    if (!response.ok) {
      this.retryLater()
      throw await toApiError(response)
    }
    const wasSignedIn = this.isSignedIn
    this.accept((await response.json()) as AccessTokenResponse)
    if (!wasSignedIn) {
      this.emit('signed-in')
    }
    return true
  }

  private exclusive<T>(callback: () => Promise<T>): Promise<T> {
    return this.deps.locks ? this.deps.locks.request(REFRESH_LOCK, callback) : callback()
  }

  private send(path: string, init: RequestInit, token: string | null): Promise<Response> {
    const extra: Record<string, string> = {}
    if (token) {
      extra.Authorization = `Bearer ${token}`
    }
    // FormData (uploads): the browser sets multipart/form-data with its boundary itself. A FormData body can be
    // sent again as it is, so the repeat after a refresh works for uploads too (a stream body could not).
    if (init.body !== undefined && !(init.body instanceof FormData)) {
      extra['Content-Type'] = 'application/json'
    }
    return this.call(path, {
      ...init,
      headers: this.headers({ ...extra, ...(init.headers as Record<string, string> | undefined) }),
    })
  }

  /**
   * Every API call: the base address in front of the path, and the refresh cookie included. In the cloud the panel
   * and the API are different origins of one site, so `same-origin` would not send it; `include` also covers
   * the same origin (local development behind the dev server proxy).
   */
  private call(path: string, init: RequestInit): Promise<Response> {
    return this.deps.fetch(apiUrl(this.deps.baseUrl ?? '', path), {
      ...init,
      credentials: 'include',
    })
  }

  private headers(extra: Record<string, string> = {}): Record<string, string> {
    return { 'Accept-Language': this.deps.language(), ...extra }
  }

  private accept(token: AccessTokenResponse): void {
    this.token = token.accessToken
    this.expiresAt = Date.parse(token.expiresAt)
    this.schedule()
  }

  private schedule(): void {
    const delay = Math.max(0, this.expiresAt - this.deps.now() - REFRESH_AHEAD_MS)
    this.setRefreshTimer(delay)
  }

  /** After a temporary failure: try again in a while (a 401 on a request also triggers a refresh). */
  private retryLater(): void {
    if (this.isSignedIn) {
      this.setRefreshTimer(REFRESH_RETRY_MS)
    }
  }

  private setRefreshTimer(delay: number): void {
    if (this.timer !== null) {
      this.deps.clearTimer(this.timer)
    }
    this.timer = this.deps.setTimer(() => {
      // Failures here are handled inside: temporary ones schedule another try, 401 ends the session.
      this.refresh().catch(() => undefined)
    }, delay)
  }

  private end(event: SessionEvent): void {
    const wasSignedIn = this.isSignedIn
    this.token = null
    this.expiresAt = 0
    if (this.timer !== null) {
      this.deps.clearTimer(this.timer)
      this.timer = null
    }
    if (wasSignedIn) {
      this.emit(event)
    }
  }

  private emit(event: SessionEvent): void {
    for (const listener of this.listeners) {
      listener(event)
    }
  }
}
