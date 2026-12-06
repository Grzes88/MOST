export const supportedLocales = ['pl', 'en'] as const
export type Locale = (typeof supportedLocales)[number]

/** Used when neither the saved choice nor the browser gives a supported language. */
export const fallbackLocale: Locale = 'en'

/** Where the chosen language is remembered in the browser (also before signing in). */
export const LOCALE_STORAGE_KEY = 'most.locale'

export function isSupportedLocale(value: string | null | undefined): value is Locale {
  return supportedLocales.includes(value as Locale)
}

/**
 * Language before the profile is known: saved choice → first supported browser language (exact or base) → English.
 * After signing in, the language from the profile wins (stores/session.ts).
 */
export function pickLocale(saved: string | null, browserLanguages: readonly string[]): Locale {
  if (isSupportedLocale(saved)) {
    return saved
  }

  for (const language of browserLanguages) {
    const lower = language.toLowerCase()
    const base = lower.split('-')[0]
    if (isSupportedLocale(lower)) {
      return lower
    }
    if (isSupportedLocale(base)) {
      return base
    }
  }

  return fallbackLocale
}
