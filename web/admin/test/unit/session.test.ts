import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '~/utils/api/errors'
import {
  REFRESH_AHEAD_MS,
  REFRESH_LOCK,
  REFRESH_RETRY_MS,
  SessionManager,
  type SessionChannel,
  type SessionDeps,
} from '~/utils/api/session'

const NOW = Date.parse('2026-11-30T12:00:00Z')

function token(name: string, minutes = 60) {
  return { accessToken: name, expiresAt: new Date(NOW + minutes * 60_000).toISOString() }
}

function json(status: number, body?: unknown): Response {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

function error(status: number, code: string): Response {
  return json(status, { code, reason: code, errors: null, traceId: 't', statusCode: status })
}

/** A pair of channels connected like two tabs on one BroadcastChannel. */
function channelPair(): [SessionChannel, SessionChannel] {
  const a = new EventTarget()
  const b = new EventTarget()
  const make = (self: EventTarget, other: EventTarget): SessionChannel => ({
    postMessage: (data) => other.dispatchEvent(new MessageEvent('message', { data })),
    addEventListener: (type, listener) => self.addEventListener(type, listener as EventListener),
  })
  return [make(a, b), make(b, a)]
}

describe('SessionManager', () => {
  let fetchMock: ReturnType<typeof vi.fn>
  let lockRequests: string[]

  function create(overrides: Partial<SessionDeps> = {}): SessionManager {
    return new SessionManager({
      fetch: fetchMock as unknown as typeof fetch,
      locks: {
        request: (name, callback) => {
          lockRequests.push(name)
          return callback()
        },
      },
      language: () => 'pl',
      now: () => Date.now(),
      setTimer: (callback, delay) => setTimeout(callback, delay),
      clearTimer: (timer) => clearTimeout(timer as ReturnType<typeof setTimeout>),
      ...overrides,
    })
  }

  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(NOW)
    fetchMock = vi.fn()
    lockRequests = []
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('shares one refresh between concurrent 401s and repeats each request with the new token', async () => {
    let releaseRefresh!: () => void
    const refreshDone = new Promise<void>((resolve) => (releaseRefresh = resolve))
    fetchMock.mockImplementation(async (url: string, init: RequestInit) => {
      const auth = (init.headers as Record<string, string>).Authorization
      if (url === '/api/account/sign-in') return json(200, token('old'))
      if (url === '/api/account/refresh') {
        await refreshDone
        return json(200, token('new'))
      }
      return auth === 'Bearer new' ? json(200, { url }) : error(401, 'common.unauthorized')
    })
    const session = create()
    await session.signIn('anna@example.com', 'secret')

    const results = Promise.all([
      session.request<{ url: string }>('/api/a'),
      session.request<{ url: string }>('/api/b'),
      session.request<{ url: string }>('/api/c'),
    ])
    await vi.waitFor(() =>
      expect(fetchMock.mock.calls.filter(([u]) => u === '/api/account/refresh')).toHaveLength(1),
    )
    releaseRefresh()

    expect(await results).toEqual([{ url: '/api/a' }, { url: '/api/b' }, { url: '/api/c' }])
    expect(fetchMock.mock.calls.filter(([u]) => u === '/api/account/refresh')).toHaveLength(1)
    expect(lockRequests).toEqual([REFRESH_LOCK])
  })

  it('repeats a request without refreshing again when another request already renewed the token', async () => {
    let calls = 0
    fetchMock.mockImplementation(async (url: string, init: RequestInit) => {
      const auth = (init.headers as Record<string, string>).Authorization
      if (url === '/api/account/sign-in') return json(200, token('old'))
      if (url === '/api/account/refresh') return json(200, token('new'))
      calls++
      // The first call is slow and still carries the old token when the refresh finishes.
      return auth === 'Bearer new' ? json(200, 'ok') : error(401, 'common.unauthorized')
    })
    const session = create()
    await session.signIn('anna@example.com', 'secret')

    expect(await session.request('/api/a')).toBe('ok')
    expect(await session.request('/api/b')).toBe('ok')

    expect(fetchMock.mock.calls.filter(([u]) => u === '/api/account/refresh')).toHaveLength(1)
    expect(calls).toBe(3)
  })

  it('sends FormData without the JSON content type and repeats it after a refresh', async () => {
    const uploads: { auth: string; contentType: string | undefined; body: unknown }[] = []
    fetchMock.mockImplementation(async (url: string, init: RequestInit) => {
      const headers = init.headers as Record<string, string>
      if (url === '/api/account/sign-in') return json(200, token('old'))
      if (url === '/api/account/refresh') return json(200, token('new'))
      uploads.push({
        auth: headers.Authorization ?? '',
        contentType: headers['Content-Type'],
        body: init.body,
      })
      return headers.Authorization === 'Bearer new'
        ? json(201, { id: 'img-1' })
        : error(401, 'common.unauthorized')
    })
    const session = create()
    await session.signIn('anna@example.com', 'secret')
    const form = new FormData()
    form.append('file', new Blob(['jpeg'], { type: 'image/jpeg' }), 'photo.jpg')
    form.append('altText', 'Żurek')

    const result = await session.request('/api/workspaces/w-1/media', {
      method: 'POST',
      body: form,
    })

    expect(result).toEqual({ id: 'img-1' })
    expect(fetchMock.mock.calls.filter(([u]) => u === '/api/account/refresh')).toHaveLength(1)
    expect(uploads.map((u) => u.auth)).toEqual(['Bearer old', 'Bearer new'])
    // No JSON header: the browser adds multipart/form-data with the boundary.
    expect(uploads.every((u) => u.contentType === undefined)).toBe(true)
    // The same FormData, still complete, goes out again.
    expect(uploads[1]?.body).toBe(form)
    expect((uploads[1]?.body as FormData).get('altText')).toBe('Żurek')
    expect((uploads[1]?.body as FormData).get('file')).toBeInstanceOf(Blob)
  })

  it('still sends JSON bodies with the JSON content type', async () => {
    fetchMock.mockImplementation(async (url: string) =>
      url === '/api/account/sign-in' ? json(200, token('old')) : json(204),
    )
    const session = create()
    await session.signIn('anna@example.com', 'secret')

    await session.request('/api/x', { method: 'PUT', body: JSON.stringify({ a: 1 }) })

    const headers = fetchMock.mock.calls.at(-1)?.[1].headers as Record<string, string>
    expect(headers['Content-Type']).toBe('application/json')
  })

  it.each([
    ['429', () => error(429, 'common.too_many_requests')],
    ['500', () => error(500, 'common.unexpected')],
    [
      'network error',
      () => {
        throw new TypeError('Failed to fetch')
      },
    ],
  ])('keeps the session when the refresh fails temporarily (%s)', async (_, refreshResult) => {
    fetchMock.mockImplementation(async (url: string) => {
      if (url === '/api/account/sign-in') return json(200, token('old'))
      if (url === '/api/account/refresh') return refreshResult()
      return error(401, 'common.unauthorized')
    })
    const session = create()
    const events: string[] = []
    session.onChange((event) => events.push(event))
    await session.signIn('anna@example.com', 'secret')

    const failure = session.request('/api/a')

    await expect(failure).rejects.toThrow()
    expect(session.isSignedIn).toBe(true)
    expect(events).toEqual(['signed-in'])
  })

  it('shows the API reason when the refresh is rate limited', async () => {
    fetchMock.mockImplementation(async (url: string) => {
      if (url === '/api/account/sign-in') return json(200, token('old'))
      if (url === '/api/account/refresh') return error(429, 'common.too_many_requests')
      return error(401, 'common.unauthorized')
    })
    const session = create()
    await session.signIn('anna@example.com', 'secret')

    const failure = await session.request('/api/a').catch((e: unknown) => e)

    expect(failure).toBeInstanceOf(ApiError)
    expect((failure as ApiError).response.code).toBe('common.too_many_requests')
  })

  it('tries the refresh again after a temporary failure', async () => {
    let refreshes = 0
    fetchMock.mockImplementation(async (url: string, init: RequestInit) => {
      const auth = (init.headers as Record<string, string>).Authorization
      if (url === '/api/account/sign-in') return json(200, token('old'))
      if (url === '/api/account/refresh') {
        refreshes++
        return refreshes === 1 ? error(503, 'common.unexpected') : json(200, token('new'))
      }
      return auth === 'Bearer new' ? json(200, 'ok') : error(401, 'common.unauthorized')
    })
    const session = create()
    await session.signIn('anna@example.com', 'secret')
    await expect(session.request('/api/a')).rejects.toBeInstanceOf(ApiError)

    await vi.advanceTimersByTimeAsync(REFRESH_RETRY_MS)

    expect(refreshes).toBe(2)
    expect(await session.request('/api/a')).toBe('ok')
    expect(session.isSignedIn).toBe(true)
  })

  it('ends the session when the refresh fails, and the request fails', async () => {
    fetchMock.mockImplementation(async (url: string) => {
      if (url === '/api/account/sign-in') return json(200, token('old'))
      if (url === '/api/account/refresh') return error(401, 'identity.refresh_token_invalid')
      return error(401, 'common.unauthorized')
    })
    const session = create()
    const events: string[] = []
    session.onChange((event) => events.push(event))
    await session.signIn('anna@example.com', 'secret')

    await expect(session.request('/api/a')).rejects.toBeInstanceOf(ApiError)

    expect(session.isSignedIn).toBe(false)
    expect(events).toEqual(['signed-in', 'expired'])
  })

  it('refreshes ahead of expiry', async () => {
    fetchMock.mockImplementation(async (url: string) =>
      url === '/api/account/sign-in'
        ? json(200, token('first', 10))
        : json(200, token('second', 60)),
    )
    const session = create()
    await session.signIn('anna@example.com', 'secret')

    await vi.advanceTimersByTimeAsync(10 * 60_000 - REFRESH_AHEAD_MS - 1)
    expect(fetchMock.mock.calls.filter(([u]) => u === '/api/account/refresh')).toHaveLength(0)

    await vi.advanceTimersByTimeAsync(1)
    expect(fetchMock.mock.calls.filter(([u]) => u === '/api/account/refresh')).toHaveLength(1)
    expect(session.isSignedIn).toBe(true)
  })

  it('restores the session from the refresh cookie after a reload', async () => {
    fetchMock.mockImplementation(async (url: string) =>
      url === '/api/account/refresh' ? json(200, token('restored')) : json(200, 'ok'),
    )
    const session = create()

    expect(await session.restore()).toBe(true)
    expect(session.isSignedIn).toBe(true)
    await session.request('/api/a')

    const [, init] = fetchMock.mock.calls.at(-1)!
    expect((init.headers as Record<string, string>).Authorization).toBe('Bearer restored')
    expect(init.credentials).toBe('include')
  })

  it('calls the API at the base address with the cookie included in every call', async () => {
    const base = 'https://api.example.test'
    fetchMock.mockImplementation(async (url: string) => {
      if (url === `${base}/api/account/sign-in`) return json(200, token('first'))
      if (url === `${base}/api/account/refresh`) return json(200, token('second'))
      if (url === `${base}/api/a`) return json(200, 'ok')
      return json(204)
    })
    const session = create({ baseUrl: base })

    await session.signIn('a@b.c', 'secret')
    await session.request('/api/a')
    await session.refresh()
    await session.signOut()

    const urls = fetchMock.mock.calls.map(([url]) => url as string)
    expect(urls).toEqual([
      `${base}/api/account/sign-in`,
      `${base}/api/a`,
      `${base}/api/account/refresh`,
      `${base}/api/account/sign-out`,
    ])
    for (const [, init] of fetchMock.mock.calls) {
      expect((init as RequestInit).credentials).toBe('include')
    }
  })

  it('reports no session when there is no refresh cookie', async () => {
    fetchMock.mockImplementation(async () => error(401, 'identity.refresh_token_invalid'))
    const session = create()

    expect(await session.restore()).toBe(false)
    expect(session.isSignedIn).toBe(false)
  })

  it('signs out the other tabs', async () => {
    fetchMock.mockImplementation(async (url: string) =>
      url === '/api/account/sign-out' ? json(204) : json(200, token('t')),
    )
    const [first, second] = channelPair()
    const tabA = create({ channel: first })
    const tabB = create({ channel: second })
    const tabBEvents: string[] = []
    tabB.onChange((event) => tabBEvents.push(event))
    await tabA.signIn('anna@example.com', 'secret')
    await tabB.restore()

    await tabA.signOut()

    expect(tabA.isSignedIn).toBe(false)
    expect(tabB.isSignedIn).toBe(false)
    expect(tabBEvents).toContain('signed-out')
  })

  it('uses an access token issued by another call (password change) for the next requests', async () => {
    fetchMock.mockImplementation(async (url: string) =>
      url === '/api/account/sign-in' ? json(200, token('old')) : json(200, 'ok'),
    )
    const session = create()
    const events: string[] = []
    session.onChange((event) => events.push(event))
    await session.signIn('anna@example.com', 'secret')

    session.adopt(token('after-password-change'))
    await session.request('/api/a')

    const [, init] = fetchMock.mock.calls.at(-1)!
    expect((init.headers as Record<string, string>).Authorization).toBe(
      'Bearer after-password-change',
    )
    expect(events).toEqual(['signed-in'])
  })

  it('schedules the refresh from the adopted token', async () => {
    fetchMock.mockImplementation(async (url: string) =>
      url === '/api/account/sign-in' ? json(200, token('first', 60)) : json(200, token('next', 60)),
    )
    const session = create()
    await session.signIn('anna@example.com', 'secret')

    session.adopt(token('short', 5))
    await vi.advanceTimersByTimeAsync(5 * 60_000 - REFRESH_AHEAD_MS)

    expect(fetchMock.mock.calls.filter(([u]) => u === '/api/account/refresh')).toHaveLength(1)
  })

  it('sends the chosen language and never puts a refresh token in a header or body', async () => {
    fetchMock.mockImplementation(async () => json(200, token('t')))
    const session = create({ language: () => 'en' })

    await session.signIn('anna@example.com', 'secret')
    await session.refresh()

    for (const [, init] of fetchMock.mock.calls) {
      expect((init.headers as Record<string, string>)['Accept-Language']).toBe('en')
      expect(JSON.stringify(init)).not.toMatch(/refresh_?token/i)
    }
  })
})
