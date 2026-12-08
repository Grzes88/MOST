<script setup lang="ts">
import type { NewUser } from '~/utils/api/types'

definePageMeta({ name: 'operator.userNew', layout: 'operator', operator: true })

const { t } = useI18n()
const api = useApi()
const toast = useToast()
const apiError = useApiError()
const form = useTemplateRef('form')
const busy = ref(false)

async function create(user: NewUser): Promise<void> {
  busy.value = true
  try {
    await api.operator.createUser(user)
    form.value?.reset()
    toast.add({ title: t('operator.users.created', { email: user.email }), color: 'success' })
  } catch (error) {
    const fields = apiFieldErrors(error, {
      'identity.email_taken': 'email',
      'identity.password_invalid': 'password',
    })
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
    <div>
      <UButton
        :to="useMostLink('operator.users')"
        color="neutral"
        variant="link"
        icon="i-lucide-arrow-left"
        :label="t('operator.users.back')"
        class="px-0"
      />
    </div>
    <AppPageHeader :title="t('operator.users.new')" :description="t('operator.users.newHint')" />
    <UCard class="max-w-xl">
      <OperatorNewUserForm ref="form" :busy="busy" @submit="create" />
    </UCard>
  </div>
</template>
