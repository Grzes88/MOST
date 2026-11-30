<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { savePreferredLanguage } from '@/api/account'
import { setLocale, supportedLocales, type Locale } from '@/i18n'
import { useSessionStore } from '@/stores/session'

const { t, locale } = useI18n()
const session = useSessionStore()

const names = computed<Record<Locale, string>>(() => ({
  pl: t('language.pl'),
  en: t('language.en'),
}))

async function onChange(event: Event): Promise<void> {
  const chosen = (event.target as HTMLSelectElement).value as Locale
  setLocale(chosen)

  // Signed in: remember the choice on the account, so e-mails and other devices follow it too.
  if (session.me) {
    try {
      await savePreferredLanguage(chosen)
      session.me.preferredLanguage = chosen
    } catch {
      // The panel already switched; saving can be retried with the next change.
    }
  }
}
</script>

<template>
  <label class="language-switcher">
    <span>{{ t('language.label') }}</span>
    <select :value="locale" @change="onChange">
      <option v-for="code in supportedLocales" :key="code" :value="code">{{ names[code] }}</option>
    </select>
  </label>
</template>

<style scoped>
.language-switcher {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
}
</style>
