import { useNuxtApp } from '#imports'
import { vi } from 'vitest'
import type { Me, MyWorkspacePermissions } from '~/utils/api/types'

/** A stand-in for useApi() in the Nuxt tests: every call is a mock, reset before each test. */
export const fakeApi = {
  session: {
    onChange: vi.fn(() => () => undefined),
    restore: vi.fn(),
    signIn: vi.fn(),
    signOut: vi.fn(),
    adopt: vi.fn(),
  },
  health: { get: vi.fn() },
  account: {
    me: vi.fn(),
    permissions: vi.fn(),
    savePreferredLanguage: vi.fn(),
    changePassword: vi.fn(),
  },
  members: { list: vi.fn(), add: vi.fn(), change: vi.fn(), remove: vi.fn() },
  recipes: {
    list: vi.fn(),
    get: vi.fn(),
    getBySlug: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    publish: vi.fn(),
    unpublish: vi.fn(),
    remove: vi.fn(),
  },
  contentCategories: {
    list: vi.fn(),
    create: vi.fn(),
    rename: vi.fn(),
    reorder: vi.fn(),
    remove: vi.fn(),
  },
  media: { upload: vi.fn(), updateAltText: vi.fn(), remove: vi.fn() },
  site: { get: vi.fn(), update: vi.fn() },
  operator: {
    workspaces: vi.fn(),
    workspaceBySlug: vi.fn(),
    createWorkspace: vi.fn(),
    suspendWorkspace: vi.fn(),
    resumeWorkspace: vi.fn(),
    changeSiteDomain: vi.fn(),
    searchUsers: vi.fn(),
    createUser: vi.fn(),
  },
}

export const anna: Me = {
  id: 'u-anna',
  email: 'anna@example.com',
  displayName: 'Anna Nowak',
  isOperator: false,
  preferredLanguage: 'pl',
  workspaces: [
    { id: 'w-1', name: 'Moja Kuchnia', slug: 'moja-kuchnia', role: 'Owner', isSuspended: false },
  ],
}

export const operator: Me = { ...anna, id: 'u-op', displayName: 'Ola Operator', isOperator: true }

export function permissions(
  role: MyWorkspacePermissions['role'],
  granted: string[],
): MyWorkspacePermissions {
  return {
    workspaceId: 'w-1',
    workspaceName: 'Moja Kuchnia',
    workspaceSlug: 'moja-kuchnia',
    role,
    permissions: granted.map((p) => {
      const [area = '', action = ''] = p.split('.')
      return { area, action }
    }),
  }
}

/** Resets every mock and sets a signed-in session with a workspace. */
export function resetFakeApi(me: Me = anna): void {
  for (const group of Object.values(fakeApi)) {
    for (const fn of Object.values(group)) {
      fn.mockReset()
    }
  }
  fakeApi.session.onChange.mockReturnValue(() => undefined)
  fakeApi.session.restore.mockResolvedValue(true)
  fakeApi.account.me.mockResolvedValue(me)
  fakeApi.account.permissions.mockResolvedValue(
    permissions('Owner', ['Members.View', 'Members.Create', 'Members.Edit', 'Members.Delete']),
  )
  fakeApi.health.get.mockResolvedValue({ name: 'MOST', version: '0.3.0', database: 'ok' })
}

/** The panel's source language; the test browser would otherwise pick English. */
export async function usePolish(): Promise<void> {
  await useNuxtApp().$i18n.setLocale('pl')
}

/** Text of the form field (UFormField) that contains the input with this name. */
export function fieldText(root: Element, name: string): string {
  return root.querySelector(`[name="${name}"]`)?.closest('[data-orientation]')?.textContent ?? ''
}
