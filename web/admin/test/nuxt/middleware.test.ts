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

function route(
  path: string,
  meta: Record<string, unknown> = {},
  params: Record<string, string> = {},
) {
  return { path, fullPath: path, meta, params, query: {} } as unknown as RouteLocationNormalized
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

describe('auth.global middleware', () => {
  beforeEach(() => navigate.mockClear())

  it('sends a signed-out user to sign in with the target as redirect', async () => {
    freshSession(anna, false)

    await run(route('/w/w-1/members'))

    expect(navigate).toHaveBeenCalledWith({
      path: '/sign-in',
      query: { redirect: '/w/w-1/members' },
    })
  })

  it('lets anyone open a public page', async () => {
    freshSession(anna, false)

    expect(await run(route('/sign-in', { public: true }))).toBeUndefined()
    expect(navigate).not.toHaveBeenCalled()
  })

  it('opens the only workspace from the start page', async () => {
    freshSession()

    await run(route('/'))

    expect(navigate).toHaveBeenCalledWith('/w/w-1')
  })

  it('sends the operator without workspaces to the Operator Center', async () => {
    freshSession({ ...operator, workspaces: [] })

    await run(route('/'))

    expect(navigate).toHaveBeenCalledWith('/operator/workspaces')
  })

  it('keeps users without the operator flag out of the Operator Center', async () => {
    freshSession()

    await run(route('/operator/workspaces', { operator: true }))

    expect(navigate).toHaveBeenCalledWith('/forbidden')
  })

  it('checks the permission the API reports for the workspace', async () => {
    freshSession()
    fakeApi.account.permissions.mockResolvedValue(permissions('Viewer', ['Content.View']))

    await run(
      route(
        '/w/w-1/members',
        { permission: { area: 'Members', action: 'View' } },
        { workspaceId: 'w-1' },
      ),
    )

    expect(fakeApi.account.permissions).toHaveBeenCalledWith('w-1')
    expect(navigate).toHaveBeenCalledWith('/forbidden')
  })

  it('lets a member with the permission in', async () => {
    freshSession()

    const result = await run(
      route(
        '/w/w-1/members',
        { permission: { area: 'Members', action: 'View' } },
        { workspaceId: 'w-1' },
      ),
    )

    expect(result).toBeUndefined()
    expect(navigate).not.toHaveBeenCalled()
  })

  it('shows 403 for a workspace the user does not belong to', async () => {
    freshSession()
    fakeApi.account.permissions.mockRejectedValue(
      new ApiError({
        code: 'workspaces.workspace_access_denied',
        reason: '',
        errors: null,
        traceId: '',
        statusCode: 403,
      }),
    )

    await run(route('/w/w-2', {}, { workspaceId: 'w-2' }))

    expect(navigate).toHaveBeenCalledWith('/forbidden')
  })

  it('keeps the workspace on account pages and closes it in the Operator Center', async () => {
    freshSession(operator)
    await run(route('/w/w-1', {}, { workspaceId: 'w-1' }))

    await run(route('/account/password'))
    expect(useWorkspaceStore().current?.workspaceId).toBe('w-1')

    await run(route('/operator/workspaces', { operator: true }))
    expect(useWorkspaceStore().current).toBeNull()
  })
})
