<script setup lang="ts">
import type { FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'

definePageMeta({ name: 'content.recipeNew', permission: { area: 'Content', action: 'Create' } })

const { t } = useI18n()
const api = useApi()
const workspace = useWorkspaceStore()
const apiError = useApiError()

const workspaceId = computed(() => workspace.current?.workspaceId ?? '')
const workspaceSlug = computed(() => workspace.current?.workspaceSlug ?? '')
const listPath = computed(() => useMostLink('content.recipes', { workspace: workspaceSlug.value }))
const schema = computed(() => z.object({ title: recipeTitleSchema(t) }))
const state = reactive({ title: '' })
const form = useTemplateRef('form')
const busy = ref(false)

/** Creates a draft with the title only; everything else is filled in on the edit screen. */
async function onSubmit(event: FormSubmitEvent<{ title: string }>): Promise<void> {
  busy.value = true
  try {
    const id = await api.recipes.create(workspaceId.value, event.data.title)
    // The address is the slug the API made from the title (create returns only the id).
    const { slug } = await api.recipes.get(workspaceId.value, id)
    await navigateTo(
      useMostLink('content.recipe', { workspace: workspaceSlug.value, recipe: slug }),
      {
        replace: true,
      },
    )
  } catch (error) {
    const fields = apiFieldErrors(error, {
      'content.title_required': 'title',
      'content.title_length': 'title',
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
      <UBreadcrumb
        :items="[
          { label: t('recipes.title'), to: listPath },
          { label: t('recipes.newRecipe.breadcrumb') },
        ]"
        class="mb-1"
      />
      <AppPageHeader
        :title="t('recipes.newRecipe.title')"
        :description="t('recipes.newRecipe.subtitle')"
      />
    </div>

    <UCard class="max-w-2xl">
      <UForm
        ref="form"
        :schema="schema"
        :state="state"
        class="flex flex-col gap-4"
        @submit="onSubmit"
      >
        <UFormField :label="t('recipes.fields.title')" name="title" required>
          <UInput
            v-model="state.title"
            class="w-full"
            autofocus
            :placeholder="t('recipes.newRecipe.placeholder')"
          />
        </UFormField>
        <div class="flex justify-end gap-2">
          <UButton color="neutral" variant="outline" :to="listPath" :label="t('common.cancel')" />
          <UButton type="submit" :loading="busy" :label="t('recipes.newRecipe.submit')" />
        </div>
      </UForm>
    </UCard>
  </div>
</template>
