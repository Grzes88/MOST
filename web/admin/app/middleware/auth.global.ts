import type { RouteLocationNormalized } from 'vue-router'
import { ApiError } from '~/utils/api/errors'
import { LEGACY_ROUTE_NAME, legacyTarget, legacyWorkspacePath } from '~/utils/legacyRoutes'

/** 403 or 404 from the API: no access, or nothing there. The panel answers both the same way. */
function isNoAccess(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 403 || error.status === 404)
}

function signInFor(to: RouteLocationNormalized) {
  return navigateTo({ path: useMostLink('auth.signIn'), query: { redirect: to.fullPath } })
}

/** Old addresses (bookmarks from before 006a) to the new ones; ids become slugs through the API. */
async function redirectLegacy(to: RouteLocationNormalized, signedIn: boolean) {
  const target = legacyTarget(to.path, to.query)
  if (target.kind === 'path') {
    return navigateTo({ path: target.path, query: target.query }, { replace: true })
  }
  if (!signedIn) {
    return signInFor(to)
  }

  const api = useApi()
  try {
    const { workspaceSlug } = await api.account.permissions(target.workspaceId)
    let recipe: string | null = null
    if (target.recipeId) {
      try {
        recipe = (await api.recipes.get(target.workspaceId, target.recipeId)).slug
      } catch (error) {
        // A deleted recipe: its list instead.
        if (!isNoAccess(error)) throw error
      }
    }
    return navigateTo(
      { path: legacyWorkspacePath(target, workspaceSlug, recipe), query: target.query },
      { replace: true },
    )
  } catch (error) {
    if (isNoAccess(error)) {
      return navigateTo(useMostLink('auth.forbidden'), { replace: true })
    }
    throw error
  }
}

/**
 * Access to every page, described only by definePageMeta({ public, operator, permission }):
 * restores the session once, sends signed-out users to sign in, checks the operator flag, opens the workspace of
 * the address (`/{slug}`) and checks the permission the API reports for it.
 */
export default defineNuxtRouteMiddleware(async (to) => {
  const session = useSessionStore()
  await session.ensureRestored()
  const signedIn = session.status === 'signedIn'

  if (to.name === LEGACY_ROUTE_NAME) {
    return redirectLegacy(to, signedIn)
  }
  if (to.meta.public) {
    return signedIn && to.name === 'auth.signIn'
      ? navigateTo(safeRedirect(to.query.redirect))
      : undefined
  }
  if (!signedIn) {
    return signInFor(to)
  }
  if (to.meta.operator && !session.isOperator) {
    return navigateTo(useMostLink('auth.forbidden'))
  }

  // Start: straight into the user's first workspace.
  if (to.name === 'home') {
    const first = session.me?.workspaces[0]
    if (first) {
      return navigateTo(useMostLink('workspace.overview', { workspace: first.slug }))
    }
    return session.isOperator ? navigateTo(useMostLink('operator.workspaces')) : undefined
  }

  const workspace = useWorkspaceStore()
  const slug = to.params.workspace
  if (typeof slug !== 'string') {
    // Account pages (password change) keep the workspace the user came from: its menu and switcher stay.
    if (!String(to.name ?? '').startsWith('account.')) {
      workspace.close()
    }
    return
  }

  try {
    if (!(await workspace.openBySlug(slug))) {
      return navigateTo(useMostLink('auth.forbidden'))
    }
  } catch (error) {
    if (isNoAccess(error)) {
      return navigateTo(useMostLink('auth.forbidden'))
    }
    throw error
  }

  const permission = to.meta.permission
  if (permission && !workspace.can(permission.area, permission.action)) {
    return navigateTo(useMostLink('auth.forbidden'))
  }
})
