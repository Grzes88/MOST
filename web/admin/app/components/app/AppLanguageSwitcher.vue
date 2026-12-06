<script setup lang="ts">
import { supportedLocales, type Locale } from '~/utils/locale'

const { t } = useI18n()
const { locale, change } = useLocaleSwitch()

const items = computed(() =>
  supportedLocales.map((code) => ({
    value: code,
    label: code === 'pl' ? t('language.pl') : t('language.en'),
  })),
)

const selected = computed({
  get: () => locale.value as Locale,
  set: (value: Locale) => void change(value),
})
</script>

<template>
  <USelect
    v-model="selected"
    :items="items"
    :aria-label="t('language.label')"
    icon="i-lucide-languages"
    variant="ghost"
    class="w-36"
  />
</template>
