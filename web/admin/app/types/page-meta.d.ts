import type { Area, PermissionAction } from '~/utils/api/types'

declare module '#app' {
  interface PageMeta {
    /** Reachable without signing in. */
    public?: boolean
    /** Only for the operator. */
    operator?: boolean
    /** Needed in the workspace from the route (checked with the permissions the API reports). */
    permission?: { area: Area; action: PermissionAction }
  }
}

export {}
