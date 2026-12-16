<script setup lang="ts">
import type { FormError, FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'

const props = defineProps<{ domain: string | null; busy?: boolean }>()
const emit = defineEmits<{ submit: [domain: string | null] }>()

const { t } = useI18n()
const form = useTemplateRef('form')

/** A host name as the API accepts it (WorkspaceSite.IsValidDomain): no scheme, path or port, at least two labels. */
const DOMAIN_PATTERN = /^(?=.{1,253}$)([a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$/

const schema = computed(() =>
  z.object({
    domain: z
      .string()
      .trim()
      .toLowerCase()
      .refine((value) => value === '' || DOMAIN_PATTERN.test(value.replace(/\.$/, '')), {
        message: t('operator.workspaces.domainInvalid'),
      }),
  }),
)
const state = reactive({ domain: props.domain ?? '' })

function onSubmit(event: FormSubmitEvent<z.output<typeof schema.value>>): void {
  emit('submit', event.data.domain.replace(/\.$/, '') || null)
}

defineExpose({ setErrors: (errors: FormError[]) => form.value?.setErrors(errors) })
</script>

<template>
  <UForm ref="form" :schema="schema" :state="state" class="flex flex-col gap-4" @submit="onSubmit">
    <UFormField
      :label="t('operator.workspaces.domain')"
      name="domain"
      :help="t('operator.workspaces.domainHelp')"
    >
      <UInput
        v-model="state.domain"
        class="w-full"
        inputmode="url"
        autocomplete="off"
        spellcheck="false"
        :placeholder="t('operator.workspaces.domainPlaceholder')"
      />
    </UFormField>
    <div class="flex justify-end gap-2">
      <slot name="cancel" />
      <UButton type="submit" :loading="busy" :label="t('operator.workspaces.domainSave')" />
    </div>
  </UForm>
</template>
