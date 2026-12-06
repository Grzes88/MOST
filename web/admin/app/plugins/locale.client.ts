import { LOCALE_STORAGE_KEY, pickLocale } from '~/utils/locale'

/** The language before signing in: saved choice → browser → English (the profile wins later, stores/session.ts). */
export default defineNuxtPlugin({
  name: 'most-locale',
  dependsOn: ['i18n:plugin'],
  async setup(nuxtApp) {
    const i18n = nuxtApp.$i18n
    await i18n.setLocale(pickLocale(localStorage.getItem(LOCALE_STORAGE_KEY), navigator.languages))
    watch(
      i18n.locale,
      (locale) => {
        document.documentElement.lang = locale
      },
      { immediate: true },
    )
  },
})
