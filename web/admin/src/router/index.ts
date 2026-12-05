import { createRouter, createWebHistory } from 'vue-router'
import { ApiError } from '@/api/errors'
import { useSessionStore } from '@/stores/session'
import { useWorkspaceStore, type Area, type PermissionAction } from '@/stores/workspace'
import { safeRedirect } from './redirect'

declare module 'vue-router' {
  interface RouteMeta {
    /** Reachable without signing in. */
    public?: boolean
    /** Only for the operator. */
    operator?: boolean
    /** Needed in the workspace from the route (checked with the permissions the API reports). */
    permission?: { area: Area; action: PermissionAction }
  }
}

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/sign-in',
      name: 'sign-in',
      component: () => import('@/views/SignInView.vue'),
      meta: { public: true },
    },
    {
      path: '/',
      name: 'start',
      component: () => import('@/views/StartView.vue'),
    },
    {
      path: '/w/:workspaceId',
      component: () => import('@/views/WorkspaceLayout.vue'),
      children: [
        {
          path: '',
          name: 'workspace',
          component: () => import('@/views/WorkspaceHomeView.vue'),
        },
        {
          path: 'members',
          name: 'members',
          component: () => import('@/views/MembersView.vue'),
          meta: { permission: { area: 'Members', action: 'View' } },
        },
      ],
    },
    {
      path: '/operator/workspaces',
      name: 'operator-workspaces',
      component: () => import('@/views/OperatorWorkspacesView.vue'),
      meta: { operator: true },
    },
    {
      path: '/operator/users/new',
      name: 'operator-new-user',
      component: () => import('@/views/OperatorNewUserView.vue'),
      meta: { operator: true },
    },
    {
      path: '/forbidden',
      name: 'forbidden',
      component: () => import('@/views/MessageView.vue'),
      props: { kind: 'forbidden' },
    },
    {
      path: '/:pathMatch(.*)*',
      name: 'not-found',
      component: () => import('@/views/MessageView.vue'),
      props: { kind: 'notFound' },
    },
  ],
})

router.beforeEach(async (to) => {
  const session = useSessionStore()
  await session.ensureRestored()
  const signedIn = session.status === 'signedIn'

  if (to.meta.public) {
    return signedIn && to.name === 'sign-in' ? safeRedirect(to.query.redirect) : true
  }
  if (!signedIn) {
    return { name: 'sign-in', query: { redirect: to.fullPath } }
  }
  if (to.meta.operator && !session.isOperator) {
    return { name: 'forbidden' }
  }

  // Start: straight into the user's first workspace.
  if (to.name === 'start') {
    const first = session.me?.workspaces[0]
    if (first) {
      return { name: 'workspace', params: { workspaceId: first.id } }
    }
    return session.isOperator ? { name: 'operator-workspaces' } : true
  }

  const workspace = useWorkspaceStore()
  const workspaceId = to.params.workspaceId
  if (typeof workspaceId !== 'string') {
    workspace.close()
    return true
  }

  try {
    await workspace.open(workspaceId)
  } catch (error) {
    if (error instanceof ApiError && (error.status === 403 || error.status === 404)) {
      return { name: 'forbidden' }
    }
    throw error
  }

  const permission = to.meta.permission
  if (permission && !workspace.can(permission.area, permission.action)) {
    return { name: 'forbidden' }
  }
  return true
})

export default router
