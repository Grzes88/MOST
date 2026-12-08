<script setup lang="ts">
import type { TabsItem } from '@nuxt/ui'
import type { ContentCategory, ContentPublicationState } from '~/utils/api/types'

definePageMeta({ name: 'content.recipes', permission: { area: 'Content', action: 'View' } })

const PAGE_SIZE = 20

const { t, n } = useI18n()
const api = useApi()
const toast = useToast()
const route = useRoute()
const router = useRouter()
const workspace = useWorkspaceStore()
const apiError = useApiError()

const workspaceId = computed(() => workspace.current?.workspaceId ?? '')
const workspaceSlug = computed(() => workspace.current?.workspaceSlug ?? '')
const newRecipePath = computed(() =>
  useMostLink('content.recipeNew', { workspace: workspaceSlug.value }),
)
const canCreate = computed(() => workspace.can('Content', 'Create'))
const canEdit = computed(() => workspace.can('Content', 'Edit'))
const canDelete = computed(() => workspace.can('Content', 'Delete'))

// Tabs: recipes and categories, each with its own address (/{przestrzen}/przepisy, /{przestrzen}/kategorie;
// pages/[workspace]/categories.vue shows this page), so the tab survives a reload.
const tab = computed({
  get: () => (route.name === 'content.categories' ? 'categories' : 'recipes'),
  set: (value: string) =>
    router.replace(
      useMostLink(value === 'categories' ? 'content.categories' : 'content.recipes', {
        workspace: workspaceSlug.value,
      }),
    ),
})
const tabs = computed<TabsItem[]>(() => [
  { label: t('recipes.tabs.recipes'), value: 'recipes', icon: 'i-lucide-book-open' },
  { label: t('recipes.tabs.categories'), value: 'categories', icon: 'i-lucide-folder-tree' },
])

// Filters
const search = ref('')
const query = ref('')
const statusFilter = ref<'all' | ContentPublicationState>('all')
const categoryFilter = ref<string>('all')
const page = ref(1)

let timer: ReturnType<typeof setTimeout> | undefined
watch(search, (value) => {
  clearTimeout(timer)
  timer = setTimeout(() => {
    page.value = 1
    query.value = value
  }, 300)
})
onBeforeUnmount(() => clearTimeout(timer))
watch([statusFilter, categoryFilter], () => (page.value = 1))

const { data, status } = await useAsyncData(
  () => `recipes-${workspaceId.value}`,
  () =>
    api.recipes.list(workspaceId.value, {
      search: query.value,
      status: statusFilter.value === 'all' ? undefined : statusFilter.value,
      categoryId: categoryFilter.value === 'all' ? undefined : categoryFilter.value,
      page: page.value,
      pageSize: PAGE_SIZE,
    }),
  { watch: [query, statusFilter, categoryFilter, page] },
)
const recipes = computed(() => data.value?.items ?? [])
const totalCount = computed(() => data.value?.totalCount ?? 0)
const filtered = computed(
  () => query.value !== '' || statusFilter.value !== 'all' || categoryFilter.value !== 'all',
)

const {
  data: categoryData,
  status: categoryStatus,
  refresh: refreshCategories,
} = await useAsyncData(
  () => `recipe-categories-${workspaceId.value}`,
  () => api.contentCategories.list(workspaceId.value),
)
const categories = computed(() => categoryData.value?.items ?? [])

const statusItems = computed(() => [
  { label: t('recipes.filters.allStatuses'), value: 'all' },
  { label: t('recipes.filters.drafts'), value: 'Draft' },
  { label: t('recipes.filters.scheduled'), value: 'Scheduled' },
  { label: t('recipes.filters.published'), value: 'Published' },
])
const categoryItems = computed(() => [
  { label: t('recipes.filters.allCategories'), value: 'all' },
  ...categories.value.map((c) => ({ label: c.name, value: c.id })),
])

// Categories
const busy = ref(false)
const categoryList = useTemplateRef('categoryList')
const removing = ref<ContentCategory | null>(null)

async function runCategory(action: () => Promise<unknown>): Promise<boolean> {
  busy.value = true
  try {
    await action()
    return true
  } catch (error) {
    apiError.notify(error)
    return false
  } finally {
    busy.value = false
    await refreshCategories()
  }
}

async function addCategory(name: string): Promise<void> {
  busy.value = true
  try {
    await api.contentCategories.create(workspaceId.value, name)
    categoryList.value?.resetAdd()
    toast.add({ title: t('recipes.categories.added', { name }), color: 'success' })
    await refreshCategories()
  } catch (error) {
    const fields = apiFieldErrors(error, {
      'content.category_name_required': 'name',
      'content.category_name_length': 'name',
      'common.duplicate': 'name',
      'content.slug_taken': 'name',
    })
    if (fields.length > 0) {
      categoryList.value?.setAddErrors(fields)
    } else {
      apiError.notify(error)
    }
  } finally {
    busy.value = false
  }
}

function renameCategory(category: ContentCategory, name: string): Promise<boolean> {
  return runCategory(() => api.contentCategories.rename(workspaceId.value, category.id, name))
}

function reorderCategories(ids: string[]): Promise<boolean> {
  return runCategory(() => api.contentCategories.reorder(workspaceId.value, ids))
}

async function confirmRemoveCategory(): Promise<void> {
  const category = removing.value
  if (!category) {
    return
  }
  removing.value = null
  // content.category_in_use (409) comes with a translated reason: move the recipes first.
  const removed = await runCategory(() =>
    api.contentCategories.remove(workspaceId.value, category.id),
  )
  if (removed) {
    toast.add({ title: t('recipes.categories.removed', { name: category.name }), color: 'success' })
  }
}
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader
      :title="t('recipes.title')"
      :description="t('recipes.count', { count: n(totalCount, 'integer') }, totalCount)"
    >
      <template #actions>
        <UButton
          v-if="canCreate"
          :to="newRecipePath"
          icon="i-lucide-plus"
          :label="t('recipes.new')"
        />
      </template>
    </AppPageHeader>

    <UTabs v-model="tab" :items="tabs" variant="link" :content="false" class="w-full" />

    <template v-if="tab === 'recipes'">
      <div class="flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:items-center">
        <UInput
          v-model="search"
          type="search"
          icon="i-lucide-search"
          :placeholder="t('recipes.filters.search')"
          :aria-label="t('recipes.filters.search')"
          class="w-full sm:w-64"
        />
        <USelect
          v-model="statusFilter"
          :items="statusItems"
          :aria-label="t('recipes.filters.status')"
          class="w-full sm:w-48"
        />
        <USelect
          v-model="categoryFilter"
          :items="categoryItems"
          :aria-label="t('recipes.filters.category')"
          class="w-full sm:w-52"
        />
      </div>

      <UCard :ui="{ body: 'p-0 sm:p-0' }">
        <UAlert
          v-if="status === 'error'"
          color="error"
          variant="subtle"
          :title="t('recipes.list.loadFailed')"
          class="m-4"
        />
        <UEmpty
          v-else-if="status !== 'pending' && recipes.length === 0"
          icon="i-lucide-book-open"
          :title="filtered ? t('recipes.list.notFound') : t('recipes.list.empty')"
          :description="filtered ? undefined : t('recipes.list.emptyHint')"
          class="py-12"
        >
          <template v-if="!filtered && canCreate" #actions>
            <UButton :to="newRecipePath" icon="i-lucide-plus" :label="t('recipes.new')" />
          </template>
        </UEmpty>
        <RecipeTable
          v-else
          :recipes="recipes"
          :workspace="workspaceSlug"
          :loading="status === 'pending'"
        />
      </UCard>

      <UPagination
        v-if="totalCount > PAGE_SIZE"
        v-model:page="page"
        :total="totalCount"
        :items-per-page="PAGE_SIZE"
        class="self-center"
      />
    </template>

    <UCard v-else :ui="{ header: 'text-[17px]' }" class="max-w-3xl">
      <template #header>{{ t('recipes.categories.title') }}</template>
      <UAlert
        v-if="categoryStatus === 'error'"
        color="error"
        variant="subtle"
        :title="t('recipes.categories.loadFailed')"
      />
      <RecipeCategoryList
        v-else
        ref="categoryList"
        :categories="categories"
        :can-edit="canEdit"
        :can-delete="canDelete"
        :busy="busy"
        @add="addCategory"
        @rename="renameCategory"
        @reorder="reorderCategories"
        @remove="(category) => (removing = category)"
      />
    </UCard>

    <UModal
      :open="removing !== null"
      :title="t('recipes.categories.removeTitle')"
      :description="removing ? t('recipes.categories.confirmRemove', { name: removing.name }) : ''"
      @update:open="(open) => !open && (removing = null)"
    >
      <template #footer>
        <div class="flex w-full justify-end gap-2">
          <UButton
            color="neutral"
            variant="outline"
            :label="t('common.cancel')"
            @click="removing = null"
          />
          <UButton
            color="error"
            icon="i-lucide-trash-2"
            :label="t('recipes.categories.removeConfirm')"
            @click="confirmRemoveCategory"
          />
        </div>
      </template>
    </UModal>
  </div>
</template>
