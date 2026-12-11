import { defineStore } from 'pinia'
import { ApiError } from '~/utils/api/errors'
import type { Area, MyWorkspacePermissions, PermissionAction } from '~/utils/api/types'

/**
 * The workspace from the route and what the user may do there, as the API reports it.
 * Hiding menus and buttons is for convenience only; the API enforces every permission itself.
 */
export const useWorkspaceStore = defineStore('workspace', () => {
  const api = useApi()
  const current = ref<MyWorkspacePermissions | null>(null)

  const isOwner = computed(() => current.value?.role === 'Owner')

  async function open(workspaceId: string): Promise<void> {
    if (current.value?.workspaceId === workspaceId) {
      return
    }
    current.value = null
    current.value = await api.account.permissions(workspaceId)
  }

  /**
   * Opens the workspace of a panel address (`/{slug}`). A member finds the slug among their workspaces
   * (`GET /api/account/me`); the operator, who need not be a member, asks the Operator API. Returns false for a
   * slug that leads nowhere — the same answer as for a workspace without access, so nothing tells them apart.
   */
  async function openBySlug(slug: string): Promise<boolean> {
    const wanted = slug.toLowerCase()
    if (current.value?.workspaceSlug === wanted) {
      return true
    }
    const session = useSessionStore()
    let id = session.me?.workspaces.find((w) => w.slug === wanted)?.id
    if (!id && session.isOperator) {
      try {
        id = (await api.operator.workspaceBySlug(wanted)).id
      } catch (error) {
        if (!(error instanceof ApiError && error.status === 404)) {
          throw error
        }
      }
    }
    if (!id) {
      current.value = null
      return false
    }
    await open(id)
    return true
  }

  /** Forces a reload, e.g. after the user's role or the workspace changed. */
  async function reload(): Promise<void> {
    const id = current.value?.workspaceId
    if (id) {
      current.value = await api.account.permissions(id)
    }
  }

  function can(area: Area, action: PermissionAction): boolean {
    return current.value?.permissions.some((p) => p.area === area && p.action === action) ?? false
  }

  function close(): void {
    current.value = null
  }

  return { current, isOwner, open, openBySlug, reload, can, close }
})
