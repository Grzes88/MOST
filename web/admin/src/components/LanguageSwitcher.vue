<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { setLocale, supportedLocales, type Locale } from '@/i18n'

const { t, locale } = useI18n()

const names = computed<Record<Locale, string>>(() => ({
  pl: t('language.pl'),
  en: t('language.en'),
}))

function onChange(event: Event): void {
  setLocale((event.target as HTMLSelectElement).value as Locale)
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
