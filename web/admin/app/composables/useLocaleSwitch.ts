import { LOCALE_STORAGE_KEY, type Locale } from '~/utils/locale'

/** Switches the language, remembers it in the browser and, when signed in, on the account. */
export function useLocaleSwitch() {
  const { locale, setLocale } = useI18n()
  const api = useApi()
  const session = useSessionStore()

  async function change(chosen: Locale): Promise<void> {
    await setLocale(chosen)
    localStorage.setItem(LOCALE_STORAGE_KEY, chosen)

    // Signed in: remember the choice on the account, so e-mails and other devices follow it too.
    if (session.me) {
      try {
        await api.account.savePreferredLanguage(chosen)
        session.me.preferredLanguage = chosen
      } catch {
        // The panel already switched; saving can be retried with the next change.
      }
    }
  }

  return { locale, change }
}
