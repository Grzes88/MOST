<script setup lang="ts">
import type { FormError, FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'
import type { NewUser } from '~/utils/api/types'

/** Limits of the API (User.DisplayNameMinLength/MaxLength); the password rules are checked by the API. */
const DISPLAY_NAME_MIN = 2
const DISPLAY_NAME_MAX = 80

defineProps<{ busy?: boolean }>()
const emit = defineEmits<{ submit: [user: NewUser] }>()

const { t } = useI18n()
const form = useTemplateRef('form')

const schema = computed(() =>
  z.object({
    email: z.email(t('validation.email')),
    displayName: z
      .string()
      .trim()
      .min(
        DISPLAY_NAME_MIN,
        t('operator.users.displayNameLength', { min: DISPLAY_NAME_MIN, max: DISPLAY_NAME_MAX }),
      )
      .max(
        DISPLAY_NAME_MAX,
        t('operator.users.displayNameLength', { min: DISPLAY_NAME_MIN, max: DISPLAY_NAME_MAX }),
      ),
    password: z.string().min(1, t('validation.required')),
  }),
)
type Schema = z.output<typeof schema.value>

const state = reactive({ email: '', displayName: '', password: '' })

function onSubmit(event: FormSubmitEvent<Schema>): void {
  emit('submit', { ...event.data })
  // The temporary password is handed over outside the panel; it is not kept here.
  state.password = ''
}

function reset(): void {
  Object.assign(state, { email: '', displayName: '', password: '' })
  form.value?.clear()
}

defineExpose({
  reset,
  setErrors: (errors: FormError[]) => form.value?.setErrors(errors),
})
</script>

<template>
  <UForm ref="form" :schema="schema" :state="state" class="flex flex-col gap-4" @submit="onSubmit">
    <UFormField :label="t('operator.users.email')" name="email">
      <UInput v-model="state.email" type="email" autocomplete="off" class="w-full" />
    </UFormField>
    <UFormField :label="t('operator.users.displayName')" name="displayName">
      <UInput v-model="state.displayName" autocomplete="off" class="w-full" />
    </UFormField>
    <UFormField
      :label="t('operator.users.temporaryPassword')"
      name="password"
      :help="t('operator.users.temporaryPasswordHint')"
    >
      <UInput v-model="state.password" type="password" autocomplete="new-password" class="w-full" />
    </UFormField>
    <div>
      <UButton
        type="submit"
        :loading="busy"
        icon="i-lucide-user-plus"
        :label="t('operator.users.create')"
      />
    </div>
  </UForm>
</template>
