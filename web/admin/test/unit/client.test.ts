import { describe, expect, it, vi } from 'vitest'
import { createApiClient } from '~/utils/api/client'
import type { SessionManager } from '~/utils/api/session'

function fakeSession(response: unknown) {
  return {
    request: vi.fn().mockResolvedValue(response),
    adopt: vi.fn(),
  }
}

describe('createApiClient', () => {
  it('changes the password and keeps this session with the returned token', async () => {
    const token = { accessToken: 'new', expiresAt: '2026-12-06T12:00:00Z' }
    const session = fakeSession(token)
    const api = createApiClient(session as unknown as SessionManager)

    await api.account.changePassword({ currentPassword: 'a', newPassword: 'b' })

    expect(session.request).toHaveBeenCalledWith('/api/account/password', {
      method: 'POST',
      body: JSON.stringify({ currentPassword: 'a', newPassword: 'b' }),
    })
    expect(session.adopt).toHaveBeenCalledWith(token)
  })

  it('searches operator workspaces with a trimmed term and paging', async () => {
    const session = fakeSession({ items: [] })
    const api = createApiClient(session as unknown as SessionManager)

    await api.operator.workspaces('  kuchnia ', 2, 12)

    expect(session.request).toHaveBeenCalledWith(
      '/api/operator/workspaces?page=2&pageSize=12&search=kuchnia',
    )
  })

  it('finds a workspace and a recipe by the slugs of the panel address', async () => {
    const session = fakeSession({})
    const api = createApiClient(session as unknown as SessionManager)

    await api.operator.workspaceBySlug('rondelek')
    await api.recipes.getBySlug('w1', 'zurek-na-zakwasie')

    expect(session.request).toHaveBeenCalledWith('/api/operator/workspaces/by-slug/rondelek')
    expect(session.request).toHaveBeenCalledWith(
      '/api/workspaces/w1/recipes/by-slug/zurek-na-zakwasie',
    )
  })

  it('lists recipes with only the filters that are set', async () => {
    const session = fakeSession({ items: [] })
    const api = createApiClient(session as unknown as SessionManager)

    await api.recipes.list('w-1', { search: ' żurek ', status: 'Draft', page: 2 })
    await api.recipes.list('w-1')

    expect(session.request).toHaveBeenNthCalledWith(
      1,
      '/api/workspaces/w-1/recipes?search=%C5%BCurek&status=Draft&page=2&pageSize=20',
    )
    expect(session.request).toHaveBeenNthCalledWith(
      2,
      '/api/workspaces/w-1/recipes?page=1&pageSize=20',
    )
  })

  it('creates, saves, publishes and withdraws a recipe', async () => {
    const session = fakeSession(undefined)
    const api = createApiClient(session as unknown as SessionManager)
    const base = '/api/workspaces/w-1/recipes'

    await api.recipes.create('w-1', 'Żurek')
    await api.recipes.publish('w-1', 'r-1', '2026-12-24T07:00:00.000Z')
    await api.recipes.publish('w-1', 'r-1', null)
    await api.recipes.unpublish('w-1', 'r-1')

    expect(session.request).toHaveBeenNthCalledWith(1, base, {
      method: 'POST',
      body: JSON.stringify({ title: 'Żurek' }),
    })
    expect(session.request).toHaveBeenNthCalledWith(2, `${base}/r-1/publish`, {
      method: 'POST',
      body: JSON.stringify({ publishAt: '2026-12-24T07:00:00.000Z' }),
    })
    expect(session.request).toHaveBeenNthCalledWith(3, `${base}/r-1/publish`, {
      method: 'POST',
      body: JSON.stringify({ publishAt: null }),
    })
    expect(session.request).toHaveBeenNthCalledWith(4, `${base}/r-1/unpublish`, { method: 'POST' })
  })

  it('manages recipe categories', async () => {
    const session = fakeSession(undefined)
    const api = createApiClient(session as unknown as SessionManager)
    const base = '/api/workspaces/w-1/content-categories'

    await api.contentCategories.list('w-1')
    await api.contentCategories.create('w-1', 'Zupy')
    await api.contentCategories.reorder('w-1', ['c-2', 'c-1'])

    expect(session.request).toHaveBeenNthCalledWith(1, `${base}?type=Recipe&page=1&pageSize=100`)
    expect(session.request).toHaveBeenNthCalledWith(2, base, {
      method: 'POST',
      body: JSON.stringify({ type: 'Recipe', name: 'Zupy' }),
    })
    expect(session.request).toHaveBeenNthCalledWith(3, `${base}/order`, {
      method: 'PUT',
      body: JSON.stringify({ type: 'Recipe', ids: ['c-2', 'c-1'] }),
    })
  })

  it('uploads an image as FormData with the file and the alternative text', async () => {
    const session = fakeSession({ id: 'img-1' })
    const api = createApiClient(session as unknown as SessionManager)
    const file = new File(['jpeg'], 'zurek.jpg', { type: 'image/jpeg' })

    await api.media.upload('w-1', file, ' Żurek w misce ')

    const [path, init] = session.request.mock.calls[0] as [string, RequestInit]
    expect(path).toBe('/api/workspaces/w-1/media')
    expect(init.method).toBe('POST')
    const body = init.body as FormData
    expect(body).toBeInstanceOf(FormData)
    expect((body.get('file') as File).name).toBe('zurek.jpg')
    expect(body.get('altText')).toBe('Żurek w misce')
  })

  it('reads and saves the blog settings, and lets the operator set the domain', async () => {
    const session = fakeSession(undefined)
    const api = createApiClient(session as unknown as SessionManager)
    const settings = {
      displayName: 'Rondelek',
      tagline: null,
      accentColor: '#C2410C',
      contactEmail: null,
      socialLinks: {
        youTube: null,
        instagram: null,
        facebook: null,
        tikTok: null,
        pinterest: null,
      },
      about: '**Cześć**',
      privacyPolicy: null,
    }

    await api.site.get('w-1')
    await api.site.update('w-1', settings)
    await api.operator.changeSiteDomain('w-1', 'rondelek.goodpages.eu')
    await api.operator.changeSiteDomain('w-1', null)

    expect(session.request).toHaveBeenNthCalledWith(1, '/api/workspaces/w-1/site')
    expect(session.request).toHaveBeenNthCalledWith(2, '/api/workspaces/w-1/site', {
      method: 'PUT',
      body: JSON.stringify(settings),
    })
    expect(session.request).toHaveBeenNthCalledWith(3, '/api/operator/workspaces/w-1/site/domain', {
      method: 'PUT',
      body: JSON.stringify({ domain: 'rondelek.goodpages.eu' }),
    })
    expect(session.request).toHaveBeenNthCalledWith(4, '/api/operator/workspaces/w-1/site/domain', {
      method: 'PUT',
      body: JSON.stringify({ domain: null }),
    })
  })
})
