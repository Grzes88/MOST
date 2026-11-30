import { createI18n } from 'vue-i18n'
import pl from '@/locales/pl.json'
import en from '@/locales/en.json'

export const supportedLocales = ['pl', 'en'] as const
export type Locale = (typeof supportedLocales)[number]

const storageKey = 'most.locale'
const fallbackLocale: Locale = 'en'

type MessageSchema = typeof pl

function isSupported(value: string | null | undefined): value is Locale {
  return supportedLocales.includes(value as Locale)
}

/** Saved choice → first supported browser language (exact or base) → English. */
function initialLocale(): Locale {
  const saved = localStorage.getItem(storageKey)
  if (isSupported(saved)) {
    return saved
  }

  for (const language of navigator.languages) {
    const lower = language.toLowerCase()
    const base = lower.split('-')[0]
    if (isSupported(lower)) {
      return lower
    }
    if (isSupported(base)) {
      return base
    }
  }

  return fallbackLocale
}

/** Polish: 1 → one, 2–4 (except 12–14) → few, everything else → many. */
function polishPluralRule(choice: number, choicesLength: number): number {
  if (choicesLength < 3) {
    return choice === 1 ? 0 : 1
  }

  const lastDigit = choice % 10
  const lastTwoDigits = choice % 100

  if (choice === 1) {
    return 0
  }
  if (lastDigit >= 2 && lastDigit <= 4 && (lastTwoDigits < 12 || lastTwoDigits > 14)) {
    return 1
  }
  return 2
}

const timeFormat = { hour: '2-digit', minute: '2-digit', second: '2-digit' } as const
const dateFormat = { year: 'numeric', month: 'short', day: 'numeric' } as const
const integerFormat = { maximumFractionDigits: 0 } as const

export const i18n = createI18n<[MessageSchema], Locale, false>({
  legacy: false,
  locale: initialLocale(),
  fallbackLocale,
  messages: { pl, en },
  pluralRules: { pl: polishPluralRule },
  datetimeFormats: {
    pl: { time: timeFormat, date: dateFormat },
    en: { time: timeFormat, date: dateFormat },
  },
  numberFormats: {
    pl: { integer: integerFormat },
    en: { integer: integerFormat },
  },
})

export function currentLocale(): Locale {
  return i18n.global.locale.value
}

export function setLocale(locale: Locale): void {
  i18n.global.locale.value = locale
  localStorage.setItem(storageKey, locale)
  document.documentElement.lang = locale
}

document.documentElement.lang = currentLocale()
