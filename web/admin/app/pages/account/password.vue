<script setup lang="ts">
import type { PasswordChange } from '~/utils/api/types'

definePageMeta({ name: 'account.password' })

const { t } = useI18n()
const api = useApi()
const toast = useToast()
const apiError = useApiError()
const form = useTemplateRef('form')
const busy = ref(false)

/** Business errors of the API shown at their field (the API's validation errors carry the field name). */
const fieldsByCode = {
  'identity.current_password_invalid': 'currentPassword',
  'identity.password_invalid': 'newPassword',
  'identity.new_password_same_as_current': 'newPassword',
}

async function change(values: PasswordChange): Promise<void> {
  busy.value = true
  try {
    await api.account.changePassword(values)
    form.value?.reset()
    toast.add({ title: t('account.password.changed'), color: 'success', icon: 'i-lucide-check' })
  } catch (error) {
    const fields = apiFieldErrors(error, fieldsByCode)
    if (fields.length > 0) {
      form.value?.setErrors(fields)
    } else {
      apiError.notify(error)
    }
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader
      :title="t('account.password.title')"
      :description="t('account.password.subtitle')"
    />
    <UCard class="max-w-xl">
      <AccountPasswordForm ref="form" :busy="busy" @submit="change" />
    </UCard>
  </div>
</template>
