import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { RouteLocationNormalized } from 'vue-router'
import authMiddleware from '~/middleware/auth.global'
import { ApiError } from '~/utils/api/errors'
import { anna, fakeApi, operator, permissions, resetFakeApi } from './support/fakeApi'

const { navigate } = vi.hoisted(() => ({ navigate: vi.fn((to: unknown) => to) }))
mockNuxtImport('useApi', () => () => fakeApi)
mockNuxtImport('navigateTo', () => navigate)

interface RouteParts {
  name?: string
  meta?: Record<string, unknown>
  params?: Record<string, string>
  query?: Record<string, string>
}

function route(path: string, { name, meta = {}, params = {}, query = {} }: RouteParts = {}) {
  const search = new URLSearchParams(query).toString()
  return {
    path,
    fullPath: search ? `${path}?${search}` : path,
    name,
    meta,
    params,
    query,
  } as unknown as RouteLocationNormalized
}

async function run(to: RouteLocationNormalized) {
  return await (
    authMiddleware as (to: RouteLocationNormalized, from: RouteLocationNormalized) => unknown
  )(to, to)
}

/** Each test starts with fresh stores: the session is restored once per page load, as in the browser. */
function freshSession(me = anna, restored = true) {
  resetFakeApi(me)
  fakeApi.session.restore.mockResolvedValue(restored)
  setActivePinia(createPinia())
}

function apiError(status: number, code = 'common.not_found') {
  return new ApiError({ code, reason: '', errors: null, traceId: '', statusCode: status })
}

const members = (slug = 'moja-kuchnia') =>
  route(`/${slug}/zespol`, {
    name: 'workspace.members',
    meta: { permission: { area: 'Members', action: 'View' } },
    params: { workspace: slug },
  })

const legacy = (path: string, query: Record<string, string> = {}) =>
  route(path, { name: 'legacy', meta: { public: true }, query })

describe('auth.global middleware', () => {
  beforeEach(() => navigate.mockClear())

  it('sends a signed-out user to sign in with the target as redirect', async () => {
    freshSession(anna, false)

    await run(members())

    expect(navigate).toHaveBeenCalledWith({
      path: '/logowanie',
      query: { redirect: '/moja-kuchnia/zespol' },
    })
  })

  it('lets anyone open a public page', async () => {
    freshSession(anna, false)

    expect(
      await run(route('/logowanie', { name: 'auth.signIn', meta: { public: true } })),
    ).toBeUndefined()
    expect(navigate).not.toHaveBeenCalled()
  })

  it('opens the only workspace from the start page, by its slug', async () => {
    freshSession()

    await run(route('/', { name: 'home' }))

    expect(navigate).toHaveBeenCalledWith('/moja-kuchnia')
  })

  it('sends the operator without workspaces to the Operator Center', async () => {
    freshSession({ ...operator, workspaces: [] })

    await run(route('/', { name: 'home' }))

    expect(navigate).toHaveBeenCalledWith('/operator/przestrzenie')
  })

  it('keeps users without the operator flag out of the Operator Center', async () => {
    freshSession()

    await run(
      route('/operator/przestrzenie', { name: 'operator.workspaces', meta: { operator: true } }),
    )

    expect(navigate).toHaveBeenCalledWith('/brak-dostepu')
  })

  it('finds a member’s workspace by slug in their profile and checks the permission', async () => {
    freshSession()
    fakeApi.account.permissions.mockResolvedValue(permissions('Viewer', ['Content.View']))

    await run(members())

    expect(fakeApi.account.permissions).toHaveBeenCalledWith('w-1')
    expect(fakeApi.operator.workspaceBySlug).not.toHaveBeenCalled()
    expect(navigate).toHaveBeenCalledWith('/brak-dostepu')
  })

  it('lets a member with the permission in', async () => {
    freshSession()

    const result = await run(members())

    expect(result).toBeUndefined()
    expect(navigate).not.toHaveBeenCalled()
    expect(useWorkspaceStore().current?.workspaceSlug).toBe('moja-kuchnia')
  })

  it('answers an unknown slug like no access, without asking the API', async () => {
    freshSession()

    await run(members('nie-ma-takiej'))

    expect(fakeApi.account.permissions).not.toHaveBeenCalled()
    expect(navigate).toHaveBeenCalledWith('/brak-dostepu')
  })

  it('finds a workspace the operator is not a member of through the Operator API', async () => {
    freshSession({ ...operator, workspaces: [] })
    fakeApi.operator.workspaceBySlug.mockResolvedValue({ id: 'w-1', slug: 'moja-kuchnia' })

    const result = await run(members())

    expect(fakeApi.operator.workspaceBySlug).toHaveBeenCalledWith('moja-kuchnia')
    expect(fakeApi.account.permissions).toHaveBeenCalledWith('w-1')
    expect(result).toBeUndefined()
  })

  it('shows no access for a slug the operator cannot find either', async () => {
    freshSession({ ...operator, workspaces: [] })
    fakeApi.operator.workspaceBySlug.mockRejectedValue(apiError(404))

    await run(members('nie-ma-takiej'))

    expect(navigate).toHaveBeenCalledWith('/brak-dostepu')
  })

  it('shows no access when the API refuses the workspace', async () => {
    freshSession()
    fakeApi.account.permissions.mockRejectedValue(
      apiError(403, 'workspaces.workspace_access_denied'),
    )

    await run(members())

    expect(navigate).toHaveBeenCalledWith('/brak-dostepu')
  })

  it('keeps the workspace on account pages and closes it in the Operator Center', async () => {
    freshSession(operator)
    await run(
      route('/moja-kuchnia', { name: 'workspace.overview', params: { workspace: 'moja-kuchnia' } }),
    )

    await run(route('/konto/haslo', { name: 'account.password' }))
    expect(useWorkspaceStore().current?.workspaceId).toBe('w-1')

    await run(
      route('/operator/przestrzenie', { name: 'operator.workspaces', meta: { operator: true } }),
    )
    expect(useWorkspaceStore().current).toBeNull()
  })
})

describe('old addresses (before 006a)', () => {
  beforeEach(() => navigate.mockClear())

  it.each([
    ['/sign-in', '/logowanie'],
    ['/forbidden', '/brak-dostepu'],
    ['/account/password', '/konto/haslo'],
    ['/operator/users', '/operator/uzytkownicy'],
    ['/operator/users/new', '/operator/uzytkownicy/nowy'],
    ['/operator/workspaces', '/operator/przestrzenie'],
  ])('sends %s to %s, keeping the query', async (from, to) => {
    freshSession(anna, false)

    await run(legacy(from, { redirect: '/w/w-1/members' }))

    expect(navigate).toHaveBeenCalledWith(
      { path: to, query: { redirect: '/w/w-1/members' } },
      { replace: true },
    )
  })

  it.each([
    ['/w/w-1', {}, '/moja-kuchnia'],
    ['/w/w-1/members', {}, '/moja-kuchnia/zespol'],
    ['/w/w-1/recipes', {}, '/moja-kuchnia/przepisy'],
    ['/w/w-1/recipes', { tab: 'categories' }, '/moja-kuchnia/kategorie'],
    ['/w/w-1/recipes/new', {}, '/moja-kuchnia/przepisy/nowy'],
  ])('sends %s %o to %s', async (from, query, to) => {
    freshSession()

    await run(legacy(from, query))

    expect(fakeApi.account.permissions).toHaveBeenCalledWith('w-1')
    expect(navigate).toHaveBeenCalledWith({ path: to, query: {} }, { replace: true })
  })

  it('names the recipe of an old address by its slug', async () => {
    freshSession()
    fakeApi.recipes.get.mockResolvedValue({ id: 'r-1', slug: 'zurek' })

    await run(legacy('/w/w-1/recipes/r-1'))

    expect(fakeApi.recipes.get).toHaveBeenCalledWith('w-1', 'r-1')
    expect(navigate).toHaveBeenCalledWith(
      { path: '/moja-kuchnia/przepisy/zurek', query: {} },
      { replace: true },
    )
  })

  it('sends a deleted recipe to the list', async () => {
    freshSession()
    fakeApi.recipes.get.mockRejectedValue(apiError(404))

    await run(legacy('/w/w-1/recipes/r-gone'))

    expect(navigate).toHaveBeenCalledWith(
      { path: '/moja-kuchnia/przepisy', query: {} },
      { replace: true },
    )
  })

  it('asks a signed-out user to sign in first, then comes back to the old address', async () => {
    freshSession(anna, false)

    await run(legacy('/w/w-1/members'))

    expect(fakeApi.account.permissions).not.toHaveBeenCalled()
    expect(navigate).toHaveBeenCalledWith({
      path: '/logowanie',
      query: { redirect: '/w/w-1/members' },
    })
  })

  it('shows no access for an old address of a foreign workspace', async () => {
    freshSession()
    fakeApi.account.permissions.mockRejectedValue(apiError(403))

    await run(legacy('/w/w-9'))

    expect(navigate).toHaveBeenCalledWith('/brak-dostepu', { replace: true })
  })
})
