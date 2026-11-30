import { createRouter, createWebHistory } from 'vue-router'
import { useSessionStore } from '@/stores/session'
import { safeRedirect } from './redirect'

declare module 'vue-router' {
  interface RouteMeta {
    /** Reachable without signing in. */
    public?: boolean
    /** Only for the operator. */
    operator?: boolean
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
  return true
})

export default router
