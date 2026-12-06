<script setup lang="ts">
import type { FormError, FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'
import type { NewWorkspace, OperatorUser } from '~/utils/api/types'
import { supportedLocales, type Locale } from '~/utils/locale'

/** Limits of the API (Workspace.NameMinLength/NameMaxLength, IsValidSlug, IndustryMaxLength). */
const NAME_MIN = 3
const NAME_MAX = 80
const SLUG_PATTERN = /^[a-z0-9]+(-[a-z0-9]+)*$/

defineProps<{
  busy?: boolean
  searchUsers: (term: string) => Promise<OperatorUser[]>
}>()
const emit = defineEmits<{ submit: [workspace: NewWorkspace] }>()

const { t } = useI18n()
const form = useTemplateRef('form')

const schema = computed(() =>
  z.object({
    name: z
      .string()
      .trim()
      .min(NAME_MIN, t('operator.workspaces.nameLength', { min: NAME_MIN, max: NAME_MAX }))
      .max(NAME_MAX, t('operator.workspaces.nameLength', { min: NAME_MIN, max: NAME_MAX })),
    slug: z.string().max(NAME_MAX).regex(SLUG_PATTERN, t('operator.workspaces.slugInvalid')),
    industry: z
      .string()
      .trim()
      .max(NAME_MAX, t('operator.workspaces.industryTooLong', { max: NAME_MAX })),
    defaultLanguage: z.enum(supportedLocales),
    isDemo: z.boolean(),
    owner: z.custom<OperatorUser>((value) => value != null, t('operator.workspaces.ownerRequired')),
  }),
)
type Schema = z.output<typeof schema.value>

const state = reactive<{
  name: string
  slug: string
  industry: string
  defaultLanguage: Locale
  isDemo: boolean
  owner: OperatorUser | undefined
}>({ name: '', slug: '', industry: '', defaultLanguage: 'pl', isDemo: false, owner: undefined })

// The address follows the name until the operator edits it.
const slugEdited = ref(false)
watch(
  () => state.name,
  (name) => {
    if (!slugEdited.value) {
      state.slug = slugify(name)
    }
  },
)

const languages = computed(() =>
  supportedLocales.map((code) => ({
    value: code,
    label: code === 'pl' ? t('language.pl') : t('language.en'),
  })),
)

function onSubmit(event: FormSubmitEvent<Schema>): void {
  emit('submit', {
    name: event.data.name,
    slug: event.data.slug,
    industry: event.data.industry || null,
    defaultLanguage: event.data.defaultLanguage,
    isDemo: event.data.isDemo,
    ownerUserId: event.data.owner.id,
  })
}

function reset(): void {
  Object.assign(state, {
    name: '',
    slug: '',
    industry: '',
    defaultLanguage: 'pl',
    isDemo: false,
    owner: undefined,
  })
  slugEdited.value = false
  form.value?.clear()
}

defineExpose({
  reset,
  setErrors: (errors: FormError[]) => form.value?.setErrors(errors),
})
</script>

<template>
  <UForm ref="form" :schema="schema" :state="state" class="flex flex-col gap-4" @submit="onSubmit">
    <UFormField :label="t('operator.workspaces.name')" name="name">
      <UInput
        v-model="state.name"
        :placeholder="t('operator.workspaces.namePlaceholder')"
        class="w-full"
      />
    </UFormField>
    <UFormField
      :label="t('operator.workspaces.slug')"
      name="slug"
      :help="t('operator.workspaces.slugHint')"
    >
      <UInput v-model="state.slug" class="w-full" @input="slugEdited = true" />
    </UFormField>
    <UFormField :label="t('operator.workspaces.industry')" name="industry">
      <UInput v-model="state.industry" class="w-full" />
    </UFormField>
    <UFormField :label="t('operator.workspaces.language')" name="defaultLanguage">
      <USelect v-model="state.defaultLanguage" :items="languages" class="w-full" />
    </UFormField>
    <UFormField :label="t('operator.workspaces.owner')" name="owner">
      <OperatorOwnerPicker v-model="state.owner" :search="searchUsers" />
    </UFormField>
    <UFormField name="isDemo">
      <UCheckbox v-model="state.isDemo" :label="t('operator.workspaces.demoWorkspace')" />
    </UFormField>
    <UButton type="submit" block :loading="busy" :label="t('operator.workspaces.create')" />
  </UForm>
</template>
