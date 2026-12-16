import { polishPluralRule } from '../app/utils/plural'

// Dates of the blog are shown in Polish time whatever the build machine's time zone (CI runs in UTC).
const timeZone = 'Europe/Warsaw'

/** vue-i18n options; the messages are in i18n/locales (Polish only for now, spec 006c). */
export default defineI18nConfig(() => ({
  legacy: false,
  fallbackLocale: 'pl',
  pluralRules: { pl: polishPluralRule },
  datetimeFormats: {
    pl: {
      date: { year: 'numeric', month: 'long', day: 'numeric', timeZone },
      clock: { hour: '2-digit', minute: '2-digit' },
    },
  },
}))
