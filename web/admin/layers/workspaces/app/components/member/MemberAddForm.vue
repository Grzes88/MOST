<script setup lang="ts">
import type { FormError, FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'
import type { WorkspaceRole } from '~/utils/api/types'

defineProps<{ roles: readonly WorkspaceRole[]; busy?: boolean }>()
const emit = defineEmits<{ submit: [values: { email: string; role: WorkspaceRole }] }>()

const { t } = useI18n()
const form = useTemplateRef('form')

const schema = computed(() =>
  z.object({
    email: z.email(t('validation.email')),
    role: z.enum(['Owner', 'Editor', 'Viewer']),
  }),
)
type Schema = z.output<typeof schema.value>

const state = reactive<{ email: string; role: WorkspaceRole }>({ email: '', role: 'Viewer' })

function onSubmit(event: FormSubmitEvent<Schema>): void {
  emit('submit', { ...event.data })
}

defineExpose({
  setErrors: (errors: FormError[]) => form.value?.setErrors(errors),
})
</script>

<template>
  <UForm ref="form" :schema="schema" :state="state" class="flex flex-col gap-4" @submit="onSubmit">
    <UFormField :label="t('members.email')" name="email">
      <UInput v-model="state.email" type="email" autocomplete="off" class="w-full" />
    </UFormField>
    <UFormField :label="t('members.role')" name="role">
      <MemberRoleSelect v-model="state.role" :roles="roles" class="w-full" />
    </UFormField>
    <div class="flex justify-end gap-2">
      <slot name="cancel" />
      <UButton type="submit" :loading="busy" icon="i-lucide-plus" :label="t('members.add')" />
    </div>
  </UForm>
</template>
