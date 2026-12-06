<script setup lang="ts">
import type { FormError, FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'
import type { PasswordChange } from '~/utils/api/types'

/** Same minimum as the API (AuthExtensions.PasswordMinLength); the other rules are checked by the API. */
const PASSWORD_MIN_LENGTH = 8

defineProps<{ busy?: boolean }>()
const emit = defineEmits<{ submit: [change: PasswordChange] }>()

const { t } = useI18n()
const form = useTemplateRef('form')

const schema = computed(() =>
  z
    .object({
      currentPassword: z.string().min(1, t('validation.required')),
      newPassword: z
        .string()
        .min(PASSWORD_MIN_LENGTH, t('account.password.tooShort', { min: PASSWORD_MIN_LENGTH })),
      confirmPassword: z.string().min(1, t('validation.required')),
    })
    .refine((values) => values.newPassword === values.confirmPassword, {
      path: ['confirmPassword'],
      message: t('account.password.mismatch'),
    }),
)
type Schema = z.output<typeof schema.value>

const state = reactive({ currentPassword: '', newPassword: '', confirmPassword: '' })

function onSubmit(event: FormSubmitEvent<Schema>): void {
  emit('submit', {
    currentPassword: event.data.currentPassword,
    newPassword: event.data.newPassword,
  })
}

/** After a successful change: nothing of the passwords stays in the form. */
function reset(): void {
  state.currentPassword = ''
  state.newPassword = ''
  state.confirmPassword = ''
  form.value?.clear()
}

function setErrors(errors: FormError[]): void {
  form.value?.setErrors(errors)
}

defineExpose({ reset, setErrors })
</script>

<template>
  <UForm ref="form" :schema="schema" :state="state" class="flex flex-col gap-4" @submit="onSubmit">
    <UFormField :label="t('account.password.current')" name="currentPassword">
      <UInput
        v-model="state.currentPassword"
        type="password"
        autocomplete="current-password"
        class="w-full"
      />
    </UFormField>
    <UFormField
      :label="t('account.password.new')"
      name="newPassword"
      :help="t('account.password.hint', { min: PASSWORD_MIN_LENGTH })"
    >
      <UInput
        v-model="state.newPassword"
        type="password"
        autocomplete="new-password"
        class="w-full"
      />
    </UFormField>
    <UFormField :label="t('account.password.confirm')" name="confirmPassword">
      <UInput
        v-model="state.confirmPassword"
        type="password"
        autocomplete="new-password"
        class="w-full"
      />
    </UFormField>
    <div>
      <UButton type="submit" :loading="busy" :label="t('account.password.submit')" />
    </div>
  </UForm>
</template>
