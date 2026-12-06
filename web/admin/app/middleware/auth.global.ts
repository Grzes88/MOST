import { ApiError } from '~/utils/api/errors'

/**
 * Access to every page, described only by definePageMeta({ public, operator, permission }):
 * restores the session once, sends signed-out users to sign in, checks the operator flag and the workspace
 * permission the API reports for the workspace in the route.
 */
export default defineNuxtRouteMiddleware(async (to) => {
  const session = useSessionStore()
  await session.ensureRestored()
  const signedIn = session.status === 'signedIn'

  if (to.meta.public) {
    return signedIn && to.path === '/sign-in'
      ? navigateTo(safeRedirect(to.query.redirect))
      : undefined
  }
  if (!signedIn) {
    return navigateTo({ path: '/sign-in', query: { redirect: to.fullPath } })
  }
  if (to.meta.operator && !session.isOperator) {
    return navigateTo('/forbidden')
  }

  // Start: straight into the user's first workspace.
  if (to.path === '/') {
    const first = session.me?.workspaces[0]
    if (first) {
      return navigateTo(`/w/${first.id}`)
    }
    return session.isOperator ? navigateTo('/operator/workspaces') : undefined
  }

  const workspace = useWorkspaceStore()
  const workspaceId = to.params.workspaceId
  if (typeof workspaceId !== 'string') {
    // Account pages (password change) keep the workspace the user came from: its menu and switcher stay.
    if (!to.path.startsWith('/account/')) {
      workspace.close()
    }
    return
  }

  try {
    await workspace.open(workspaceId)
  } catch (error) {
    if (error instanceof ApiError && (error.status === 403 || error.status === 404)) {
      return navigateTo('/forbidden')
    }
    throw error
  }

  const permission = to.meta.permission
  if (permission && !workspace.can(permission.area, permission.action)) {
    return navigateTo('/forbidden')
  }
})
