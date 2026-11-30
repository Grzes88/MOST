import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { getMe, type Me } from '@/api/account'
import { session } from '@/api/http'
import { setLocale, supportedLocales, type Locale } from '@/i18n'
import { useWorkspaceStore } from '@/stores/workspace'

export type SessionStatus = 'unknown' | 'signedIn' | 'signedOut'

/** Who is signed in. The access token itself stays inside the session manager, in memory only. */
export const useSessionStore = defineStore('session', () => {
  const status = ref<SessionStatus>('unknown')
  const me = ref<Me | null>(null)
  let restoring: Promise<void> | null = null

  const isOperator = computed(() => me.value?.isOperator === true)

  // Any change of who is signed in (sign-in, sign-out, expiry, also in another tab):
  // forget the previous user's workspace permissions, so they never apply to the next user.
  session.onChange((event) => {
    useWorkspaceStore().close()
    if (event !== 'signed-in') {
      status.value = 'signedOut'
      me.value = null
    }
  })

  async function loadMe(): Promise<void> {
    me.value = await getMe()
    status.value = 'signedIn'
    const language = me.value.preferredLanguage
    if (language && supportedLocales.includes(language as Locale)) {
      setLocale(language as Locale)
    }
  }

  /** Once per page load: the refresh cookie brings the session back without signing in again. */
  function ensureRestored(): Promise<void> {
    restoring ??= (async () => {
      try {
        if (await session.restore()) {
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
    await session.signIn(email, password)
    await loadMe()
  }

  async function signOut(): Promise<void> {
    await session.signOut()
  }

  return { status, me, isOperator, ensureRestored, loadMe, signIn, signOut }
})
