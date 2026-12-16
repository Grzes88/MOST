<script setup lang="ts">
import type { NewWorkspace, OperatorWorkspace } from '~/utils/api/types'

definePageMeta({ name: 'operator.workspaces', layout: 'operator', operator: true })

const PAGE_SIZE = 12

const { t, n } = useI18n()
const api = useApi()
const toast = useToast()
const session = useSessionStore()
const apiError = useApiError()

const search = ref('')
const query = ref('')
const page = ref(1)

const { data, status, refresh } = await useAsyncData(
  'operator-workspaces',
  () => api.operator.workspaces(query.value, page.value, PAGE_SIZE),
  { watch: [query, page] },
)
const workspaces = computed(() => data.value?.items ?? [])
const totalCount = computed(() => data.value?.totalCount ?? 0)

// Searches a moment after typing stops, from the first page.
let timer: ReturnType<typeof setTimeout> | undefined
watch(search, (value) => {
  clearTimeout(timer)
  timer = setTimeout(() => {
    page.value = 1
    query.value = value
  }, 300)
})
onBeforeUnmount(() => clearTimeout(timer))

const busy = ref(false)
const newForm = useTemplateRef('newForm')
const domainForm = useTemplateRef('domainForm')
const editingDomain = ref<OperatorWorkspace | null>(null)

async function searchUsers(term: string) {
  return (await api.operator.searchUsers(term)).items
}

async function create(workspace: NewWorkspace): Promise<void> {
  busy.value = true
  try {
    await api.operator.createWorkspace(workspace)
    newForm.value?.reset()
    toast.add({
      title: t('operator.workspaces.created', { name: workspace.name }),
      color: 'success',
    })
    page.value = 1
    await Promise.all([refresh(), session.loadMe()])
  } catch (error) {
    const fields = apiFieldErrors(error, {
      'workspaces.name_length': 'name',
      'workspaces.slug_invalid': 'slug',
      'workspaces.slug_taken': 'slug',
      'workspaces.industry_too_long': 'industry',
      'workspaces.default_language_invalid': 'defaultLanguage',
      'workspaces.owner_required': 'owner',
    })
    if (fields.length > 0) {
      newForm.value?.setErrors(
        fields.map((e) => (e.name === 'ownerUserId' ? { ...e, name: 'owner' } : e)),
      )
    } else {
      apiError.notify(error)
    }
  } finally {
    busy.value = false
  }
}

async function changeDomain(domain: string | null): Promise<void> {
  const workspace = editingDomain.value
  if (!workspace) return
  busy.value = true
  try {
    await api.operator.changeSiteDomain(workspace.id, domain)
    editingDomain.value = null
    toast.add({
      title: domain
        ? t('operator.workspaces.domainSaved', { name: workspace.name, domain })
        : t('operator.workspaces.domainRemoved', { name: workspace.name }),
      color: 'success',
    })
    await refresh()
  } catch (error) {
    // 409: the domain belongs to another workspace; the API explains it in the user's language.
    const fields = apiFieldErrors(error, {
      'workspaces.site_domain_taken': 'domain',
      'workspaces.site_domain_invalid': 'domain',
    })
    if (fields.length > 0) {
      domainForm.value?.setErrors(fields)
    } else {
      apiError.notify(error)
    }
  } finally {
    busy.value = false
  }
}

async function toggleSuspension(workspace: OperatorWorkspace): Promise<void> {
  busy.value = true
  try {
    await (workspace.isSuspended
      ? api.operator.resumeWorkspace(workspace.id)
      : api.operator.suspendWorkspace(workspace.id))
    await Promise.all([refresh(), session.loadMe()])
  } catch (error) {
    apiError.notify(error)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader
      :title="t('operator.workspaces.title')"
      :description="t('operator.workspaces.subtitle')"
    >
      <template #actions>
        <UInput
          v-model="search"
          type="search"
          icon="i-lucide-search"
          :placeholder="t('operator.workspaces.search')"
          :aria-label="t('operator.workspaces.search')"
          class="w-full sm:w-60"
        />
      </template>
    </AppPageHeader>

    <div class="flex flex-wrap items-start gap-5">
      <section
        class="flex min-w-0 flex-[2_1_560px] flex-col gap-4"
        :aria-label="t('operator.workspaces.list')"
      >
        <p class="text-sm text-muted">
          {{ t('operator.workspaces.count', { count: n(totalCount, 'integer') }, totalCount) }}
        </p>

        <UAlert
          v-if="status === 'error'"
          color="error"
          variant="subtle"
          :title="t('operator.workspaces.loadFailed')"
        />
        <div
          v-else-if="status === 'pending' && workspaces.length === 0"
          class="grid grid-cols-[repeat(auto-fill,minmax(min(300px,100%),1fr))] gap-4"
        >
          <USkeleton v-for="i in 4" :key="i" class="h-64 rounded-lg" />
        </div>
        <UCard v-else-if="workspaces.length === 0">
          <UEmpty
            icon="i-lucide-building-2"
            :title="query ? t('operator.workspaces.notFound') : t('operator.workspaces.empty')"
            :description="query ? undefined : t('operator.workspaces.emptyHint')"
          />
        </UCard>
        <div v-else class="grid grid-cols-[repeat(auto-fill,minmax(min(300px,100%),1fr))] gap-4">
          <OperatorWorkspaceCard
            v-for="workspace in workspaces"
            :key="workspace.id"
            :workspace="workspace"
            :busy="busy"
            @toggle-suspension="toggleSuspension"
            @edit-domain="(w) => (editingDomain = w)"
          />
        </div>

        <UPagination
          v-if="totalCount > PAGE_SIZE"
          v-model:page="page"
          :total="totalCount"
          :items-per-page="PAGE_SIZE"
          class="self-center"
        />
      </section>

      <UCard class="min-w-0 flex-[1_1_300px]" :ui="{ header: 'text-[17px]' }">
        <template #header>{{ t('operator.workspaces.new') }}</template>
        <OperatorNewWorkspaceForm
          ref="newForm"
          :busy="busy"
          :search-users="searchUsers"
          @submit="create"
        />
      </UCard>
    </div>

    <UModal
      :open="editingDomain !== null"
      :title="t('operator.workspaces.domainTitle', { name: editingDomain?.name ?? '' })"
      :description="t('operator.workspaces.domainDescription')"
      @update:open="(open) => !open && (editingDomain = null)"
    >
      <template #body>
        <OperatorSiteDomainForm
          v-if="editingDomain"
          ref="domainForm"
          :domain="editingDomain.siteDomain"
          :busy="busy"
          @submit="changeDomain"
        >
          <template #cancel>
            <UButton
              color="neutral"
              variant="outline"
              :label="t('common.cancel')"
              @click="editingDomain = null"
            />
          </template>
        </OperatorSiteDomainForm>
      </template>
    </UModal>
  </div>
</template>
