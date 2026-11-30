import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { getMyPermissions, type MyWorkspacePermissions } from '@/api/account'

export type Area =
  | 'Content'
  | 'Publications'
  | 'Channels'
  | 'Videos'
  | 'Analytics'
  | 'Reports'
  | 'Partners'
  | 'Members'
  | 'Settings'
  | 'Site'

export type PermissionAction = 'View' | 'Create' | 'Edit' | 'Publish' | 'Delete'

/**
 * The workspace from the route and what the user may do there, as the API reports it.
 * Hiding menus and buttons is for convenience only; the API enforces every permission itself.
 */
export const useWorkspaceStore = defineStore('workspace', () => {
  const current = ref<MyWorkspacePermissions | null>(null)

  const isOwner = computed(() => current.value?.role === 'Owner')

  async function open(workspaceId: string): Promise<void> {
    if (current.value?.workspaceId === workspaceId) {
      return
    }
    current.value = null
    current.value = await getMyPermissions(workspaceId)
  }

  /** Forces a reload, e.g. after the user's role or the workspace changed. */
  async function reload(): Promise<void> {
    const id = current.value?.workspaceId
    if (id) {
      current.value = await getMyPermissions(id)
    }
  }

  function can(area: Area, action: PermissionAction): boolean {
    return current.value?.permissions.some((p) => p.area === area && p.action === action) ?? false
  }

  function close(): void {
    current.value = null
  }

  return { current, isOwner, open, reload, can, close }
})
