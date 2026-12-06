import { defineStore } from 'pinia'
import type { Me } from '~/utils/api/types'
import { LOCALE_STORAGE_KEY, isSupportedLocale } from '~/utils/locale'

export type SessionStatus = 'unknown' | 'signedIn' | 'signedOut'

/** Who is signed in. The access token itself stays inside the session manager, in memory only. */
export const useSessionStore = defineStore('session', () => {
  const api = useApi()
  const i18n = useNuxtApp().$i18n
  const status = ref<SessionStatus>('unknown')
  const me = ref<Me | null>(null)
  let restoring: Promise<void> | null = null

  const isOperator = computed(() => me.value?.isOperator === true)

  // Any change of who is signed in (sign-in, sign-out, expiry, also in another tab):
  // forget the previous user's workspace permissions, so they never apply to the next user.
  api.session.onChange((event) => {
    useWorkspaceStore().close()
    if (event !== 'signed-in') {
      status.value = 'signedOut'
      me.value = null
    }
  })

  async function loadMe(): Promise<void> {
    me.value = await api.account.me()
    status.value = 'signedIn'
    const language = me.value.preferredLanguage
    if (isSupportedLocale(language)) {
      await i18n.setLocale(language)
      localStorage.setItem(LOCALE_STORAGE_KEY, language)
    }
  }

  /** Once per page load: the refresh cookie brings the session back without signing in again. */
  function ensureRestored(): Promise<void> {
    restoring ??= (async () => {
      try {
        if (await api.session.restore()) {
          await loadMe()
          return
        }
      } catch {
        // Treated as signed out; the sign-in page shows API problems.
      }
      status.value = 'signedOut'
    })()
    return restoring
  }

  async function signIn(email: string, password: string): Promise<void> {
    await api.session.signIn(email, password)
    await loadMe()
  }

  async function signOut(): Promise<void> {
    await api.session.signOut()
  }

  return { status, me, isOperator, ensureRestored, loadMe, signIn, signOut }
})
