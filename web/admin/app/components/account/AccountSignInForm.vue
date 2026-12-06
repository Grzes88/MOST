<script setup lang="ts">
import type { FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'

defineProps<{ busy?: boolean; error?: string | null }>()
const emit = defineEmits<{ submit: [values: { email: string; password: string }] }>()

const { t } = useI18n()

const schema = computed(() =>
  z.object({
    email: z.email(t('validation.email')),
    password: z.string().min(1, t('validation.required')),
  }),
)
type Schema = z.output<typeof schema.value>

const state = reactive({ email: '', password: '' })

function onSubmit(event: FormSubmitEvent<Schema>): void {
  emit('submit', { ...event.data })
  // The password is not kept in the form after it was sent.
  state.password = ''
}
</script>

<template>
  <UForm :schema="schema" :state="state" class="flex flex-col gap-4" @submit="onSubmit">
    <UFormField :label="t('signIn.email')" name="email">
      <UInput v-model="state.email" type="email" autocomplete="username" class="w-full" />
    </UFormField>
    <UFormField :label="t('signIn.password')" name="password">
      <UInput
        v-model="state.password"
        type="password"
        autocomplete="current-password"
        class="w-full"
      />
    </UFormField>
    <UAlert v-if="error" color="error" variant="subtle" :title="error" role="alert" />
    <UButton type="submit" :loading="busy" block :label="t('signIn.submit')" />
  </UForm>
</template>
