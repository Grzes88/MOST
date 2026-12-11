<script setup lang="ts">
import type { DropdownMenuItem } from '@nuxt/ui'
import { supportedLocales } from '~/utils/locale'

const { t } = useI18n()
const session = useSessionStore()
const { locale, change } = useLocaleSwitch()
const role = useCurrentRole()

const items = computed<DropdownMenuItem[][]>(() => [
  [
    {
      type: 'label',
      label: session.me?.displayName ?? '',
      description: session.me?.email ?? '',
    },
    // The role pill of the top bar is hidden below sm; there the role is shown here.
    ...(role.value
      ? [
          {
            type: 'label' as const,
            label: t('shell.rolePill', { role: role.value }),
            icon: 'i-lucide-badge-check',
            class: 'sm:hidden',
          },
        ]
      : []),
  ],
  [
    {
      label: t('language.label'),
      icon: 'i-lucide-languages',
      children: supportedLocales.map((code) => ({
        label: code === 'pl' ? t('language.pl') : t('language.en'),
        type: 'checkbox' as const,
        checked: locale.value === code,
        onSelect: () => void change(code),
      })),
    },
    {
      label: t('account.password.menu'),
      icon: 'i-lucide-key-round',
      to: useMostLink('account.password'),
    },
  ],
  [
    {
      label: t('common.signOut'),
      icon: 'i-lucide-log-out',
      onSelect: () => void session.signOut(),
    },
  ],
])
</script>

<template>
  <UDropdownMenu :items="items" :content="{ align: 'end' }" :ui="{ content: 'w-60' }">
    <UButton
      color="neutral"
      variant="ghost"
      icon="i-lucide-circle-user-round"
      :label="session.me?.displayName"
      :aria-label="t('shell.userMenu')"
      class="max-w-56"
      :ui="{ label: 'hidden sm:inline' }"
    />
  </UDropdownMenu>
</template>
