<script setup lang="ts">
definePageMeta({ name: 'auth.signIn', layout: 'auth', public: true })

const { t } = useI18n()
const route = useRoute()
const session = useSessionStore()
const apiError = useApiError()
const busy = ref(false)

async function signIn(values: { email: string; password: string }): Promise<void> {
  busy.value = true
  apiError.clear()
  try {
    await session.signIn(values.email, values.password)
    // Only internal paths: an external ?redirect= cannot send the user to another site.
    await navigateTo(safeRedirect(route.query.redirect), { replace: true })
  } catch (error) {
    apiError.show(error)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div class="flex w-full max-w-sm flex-col gap-6">
    <div class="text-center">
      <p class="font-display text-3xl font-bold text-primary">{{ t('shell.title') }}</p>
      <h1 class="mt-1 text-lg font-semibold text-highlighted">{{ t('signIn.title') }}</h1>
      <p class="text-sm text-muted">{{ t('signIn.subtitle') }}</p>
    </div>
    <UCard>
      <AccountSignInForm :busy="busy" :error="apiError.message.value" @submit="signIn" />
    </UCard>
    <div class="flex flex-col items-center gap-2">
      <AppLanguageSwitcher />
      <AppApiStatus />
    </div>
  </div>
</template>
