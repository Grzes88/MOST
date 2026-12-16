<script setup lang="ts">
import type { FormError } from '@nuxt/ui'
import type { WorkspaceSite } from '~/utils/api/types'
import {
  siteFieldName,
  siteLimits,
  siteSchema,
  toSiteFormState,
  toSiteUpdate,
  type SiteFormState,
} from '../../utils/siteForm'

definePageMeta({ name: 'site.settings', permission: { area: 'Site', action: 'View' } })

const { t } = useI18n()
const api = useApi()
const toast = useToast()
const workspace = useWorkspaceStore()
const apiError = useApiError()

const workspaceId = computed(() => workspace.current?.workspaceId ?? '')
const canEdit = computed(() => workspace.can('Site', 'Edit'))

const { data, status } = await useAsyncData(
  () => `site-${workspaceId.value}`,
  () => api.site.get(workspaceId.value),
)

const state = ref<SiteFormState | null>(null)
const domain = ref<string | null>(null)
const savedSnapshot = ref('')
const snapshot = () => JSON.stringify(state.value)
const dirty = computed(() => state.value !== null && snapshot() !== savedSnapshot.value)

function load(site: WorkspaceSite): void {
  state.value = toSiteFormState(site)
  domain.value = site.domain
  savedSnapshot.value = snapshot()
}
watch(data, (site) => site && load(site), { immediate: true })

const schema = computed(() => siteSchema(t))
const form = useTemplateRef('form')
const saving = ref(false)
const blogHome = computed(() => blogLink(domain.value, 'blog.home'))

async function save(): Promise<void> {
  if (!state.value || !canEdit.value || saving.value) return
  try {
    await form.value?.validate({})
  } catch {
    return
  }
  saving.value = true
  try {
    const update = toSiteUpdate(state.value)
    await api.site.update(workspaceId.value, update)
    // Keep what the API normalizes (trimmed texts, upper-case color) without losing the focus.
    state.value = toSiteFormState({ ...update, domain: domain.value })
    savedSnapshot.value = snapshot()
    toast.add({ title: t('site.saved'), color: 'success' })
  } catch (error) {
    const fields: FormError[] = apiFieldErrors(error).map((e) => ({
      ...e,
      name: siteFieldName(e.name),
    }))
    if (fields.length > 0) {
      form.value?.setErrors(fields)
    } else {
      apiError.notify(error)
    }
  } finally {
    saving.value = false
  }
}

// Unsaved changes: ask before leaving within the panel and before closing or reloading the tab.
const confirmLeave = () => !dirty.value || window.confirm(t('site.leaveConfirm'))
onBeforeRouteLeave(confirmLeave)
onBeforeRouteUpdate(confirmLeave)
function onBeforeUnload(event: BeforeUnloadEvent): void {
  if (dirty.value) event.preventDefault()
}
onMounted(() => window.addEventListener('beforeunload', onBeforeUnload))
onBeforeUnmount(() => window.removeEventListener('beforeunload', onBeforeUnload))

defineShortcuts({
  meta_s: {
    usingInput: true,
    handler: () => {
      void save()
    },
  },
})
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader :title="t('site.title')" :description="t('site.subtitle')">
      <template #actions>
        <span v-if="dirty" class="text-xs text-muted" role="status" data-testid="save-state">{{
          t('site.unsaved')
        }}</span>
        <UButton
          v-if="blogHome"
          :to="blogHome"
          target="_blank"
          rel="noopener noreferrer"
          external
          color="neutral"
          variant="outline"
          icon="i-lucide-external-link"
          :label="t('site.viewBlog')"
          data-testid="view-blog"
        />
        <UButton
          v-if="canEdit && state"
          class="hidden md:inline-flex"
          icon="i-lucide-save"
          :loading="saving"
          :label="t('site.save')"
          @click="save"
        />
      </template>
    </AppPageHeader>

    <div
      v-if="status === 'pending' && !state"
      class="grid gap-5 lg:grid-cols-[minmax(0,2fr)_minmax(300px,1fr)]"
    >
      <USkeleton class="h-96 rounded-lg" />
      <USkeleton class="h-96 rounded-lg" />
    </div>
    <UAlert v-else-if="!state" color="error" variant="subtle" :title="t('site.loadFailed')" />

    <template v-else>
      <UAlert
        v-if="!canEdit"
        color="info"
        variant="subtle"
        icon="i-lucide-lock"
        :title="t('site.readonly')"
      />
      <UForm
        ref="form"
        :schema="schema"
        :state="state"
        :disabled="!canEdit"
        :validate-on="['blur', 'change']"
        class="grid items-start gap-5 lg:grid-cols-[minmax(0,2fr)_minmax(300px,1fr)]"
        @submit="save"
      >
        <div class="flex min-w-0 flex-col gap-5">
          <SiteBasicsCard v-model="state" :domain="domain" :disabled="!canEdit" />
          <SiteMarkdownCard
            v-model="state.about"
            name="about"
            :title="t('site.about.title')"
            :description="t('site.about.description')"
            :max="siteLimits.aboutMax"
            :disabled="!canEdit"
          />
          <SiteMarkdownCard
            v-model="state.privacyPolicy"
            name="privacyPolicy"
            :title="t('site.privacy.title')"
            :description="t('site.privacy.description')"
            :max="siteLimits.privacyPolicyMax"
            :disabled="!canEdit"
          />
        </div>
        <div class="flex min-w-0 flex-col gap-5">
          <SiteSocialCard v-model="state" :disabled="!canEdit" />
          <SiteMarkdownCheatsheet />
        </div>
      </UForm>
    </template>

    <!-- Phone: Save sticks to the bottom edge, as on the recipe page (docs/frontend.md, "Pasek akcji na dole"). -->
    <div
      v-if="state && canEdit"
      data-testid="mobile-actions"
      class="sticky -bottom-5 z-10 -mx-5 -mb-5 flex gap-2 border-t border-default bg-default px-4 pt-3 pb-[calc(0.75rem+env(safe-area-inset-bottom))] sm:-bottom-12 sm:-mx-8 sm:-mb-12 sm:px-8 md:hidden"
    >
      <UButton
        class="flex-1 justify-center"
        icon="i-lucide-save"
        :loading="saving"
        :label="t('site.save')"
        @click="save"
      />
    </div>
  </div>
</template>
