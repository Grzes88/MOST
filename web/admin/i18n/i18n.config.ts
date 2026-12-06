import { polishPluralRule } from '../app/utils/plural'

const timeFormat = { hour: '2-digit', minute: '2-digit', second: '2-digit' } as const
const dateFormat = { year: 'numeric', month: 'short', day: 'numeric' } as const
const dateTimeFormat = { ...dateFormat, hour: '2-digit', minute: '2-digit' } as const
const shortTimeFormat = { hour: '2-digit', minute: '2-digit' } as const
const integerFormat = { maximumFractionDigits: 0 } as const

/** vue-i18n options; the messages come from i18n/locales of the app and of every layer. */
export default defineI18nConfig(() => ({
  legacy: false,
  fallbackLocale: 'en',
  pluralRules: { pl: polishPluralRule },
  datetimeFormats: {
    pl: {
      time: timeFormat,
      date: dateFormat,
      dateTime: dateTimeFormat,
      shortTime: shortTimeFormat,
    },
    en: {
      time: timeFormat,
      date: dateFormat,
      dateTime: dateTimeFormat,
      shortTime: shortTimeFormat,
    },
  },
  numberFormats: {
    pl: { integer: integerFormat },
    en: { integer: integerFormat },
  },
}))
