<script setup lang="ts">
import { ApiError } from '~/utils/api/errors'
import type { ContentPublicationState, MediaAsset, Recipe } from '~/utils/api/types'
import type { RecipeFormState } from '../../../utils/recipeForm'

definePageMeta({ name: 'content.recipe', permission: { area: 'Content', action: 'View' } })

const { t, d, locale } = useI18n()
const api = useApi()
const toast = useToast()
const route = useRoute()
const router = useRouter()
const workspace = useWorkspaceStore()
const apiError = useApiError()

const workspaceId = computed(() => workspace.current?.workspaceId ?? '')
const workspaceSlug = computed(() => workspace.current?.workspaceSlug ?? '')
const listPath = computed(() => useMostLink('content.recipes', { workspace: workspaceSlug.value }))
const routeSlug = () => String(route.params.recipe ?? '')
/**
 * The slug the recipe is loaded by. It follows the address only when the address leads to another recipe: after
 * an old slug or a slug changed by saving, the page replaces the address itself and keeps the form.
 */
const requestedSlug = ref(routeSlug())

const canEdit = computed(() => workspace.can('Content', 'Edit'))
const canCreate = computed(() => workspace.can('Content', 'Create'))
const canPublish = computed(() => workspace.can('Content', 'Publish'))
const canDelete = computed(() => workspace.can('Content', 'Delete'))

const {
  data: recipe,
  status,
  error: loadError,
} = await useAsyncData(
  () => `recipe-${workspaceId.value}-${requestedSlug.value}`,
  () => api.recipes.getBySlug(workspaceId.value, requestedSlug.value),
)
const recipeId = computed(() => recipe.value?.id ?? '')
const { data: categoryData } = await useAsyncData(
  () => `recipe-categories-${workspaceId.value}`,
  () => api.contentCategories.list(workspaceId.value),
)
const categories = computed(() => categoryData.value?.items ?? [])
// The blog domain for "Zobacz na blogu" (Site.View only; without it, or without a domain, no link).
const { data: site } = await useAsyncData(
  () => `recipe-site-${workspaceId.value}`,
  () =>
    workspace.can('Site', 'View')
      ? api.site.get(workspaceId.value).catch(() => null)
      : Promise.resolve(null),
  { lazy: true },
)

// The form, and what the API last confirmed (version, status, dates, the saved cover).
const state = ref<RecipeFormState | null>(null)
const meta = reactive({
  slug: '',
  version: 0,
  status: 'Draft' as ContentPublicationState,
  publishedAt: null as string | null,
  updatedAt: '',
})
const savedCoverId = ref<string | null>(null)
/** Covers replaced or removed since the last save; deleted once the save no longer uses them. */
const replacedCovers = new Set<string>()
/** Local date and time of publication (browser time zone). */
const publishAt = ref('')
const savedSnapshot = ref('')

const snapshot = () => JSON.stringify(state.value)
const dirty = computed(() => state.value !== null && snapshot() !== savedSnapshot.value)
const decimalSeparator = () => (locale.value === 'pl' ? ',' : '.')

function applyMeta(fresh: Recipe): void {
  meta.slug = fresh.slug
  meta.version = fresh.version
  meta.status = fresh.status
  meta.publishedAt = fresh.publishedAt
  meta.updatedAt = fresh.updatedAt
  publishAt.value = fresh.status === 'Scheduled' ? toLocalDateTimeInput(fresh.publishedAt) : ''
}

function load(fresh: Recipe): void {
  state.value = toFormState(fresh, decimalSeparator())
  savedCoverId.value = fresh.coverImage?.id ?? null
  replacedCovers.clear()
  applyMeta(fresh)
  savedSnapshot.value = snapshot()
}
watch(recipe, (fresh) => fresh && load(fresh), { immediate: true })

/** The address always shows the current slug (after an old slug, or a slug changed by saving). */
let replacingAddress = false
async function showCurrentSlug(slug: string): Promise<void> {
  if (!slug || slug === routeSlug()) return
  replacingAddress = true
  try {
    await router.replace(
      useMostLink('content.recipe', { workspace: workspaceSlug.value, recipe: slug }),
    )
  } finally {
    replacingAddress = false
  }
}
watch(() => meta.slug, showCurrentSlug, { immediate: true })
// Another recipe in the same page (a link from this one): load it.
watch(routeSlug, (slug) => {
  if (slug && slug !== meta.slug) requestedSlug.value = slug
})

/** Only a recipe readers can see right now (published, not scheduled), at its saved slug. */
const blogRecipeLink = computed(() =>
  meta.status === 'Published' && meta.slug
    ? blogLink(site.value?.domain, 'blog.recipe', { slug: meta.slug })
    : null,
)

/**
 * Viewer: everything read-only. Editor without Publish: a published or scheduled recipe is read-only, because
 * changing it changes the live page (spec 005, decision 1). The API enforces the same.
 */
const readonlyReason = computed<'viewer' | 'published' | null>(() => {
  if (!canEdit.value) return 'viewer'
  if (meta.status !== 'Draft' && !canPublish.value) return 'published'
  return null
})
const readonly = computed(() => readonlyReason.value !== null)

const schema = computed(() => recipeFormSchema(t))
const form = useTemplateRef('form')
const coverCard = useTemplateRef('coverCard')
const missing = computed(() => (state.value ? missingForPublication(state.value) : []))

const saving = ref(false)
const publishing = ref(false)
const uploading = ref(false)
const busy = computed(() => saving.value || publishing.value || uploading.value)

const saveState = computed(() => {
  if (saving.value) return t('recipes.edit.saving')
  if (dirty.value) return t('recipes.edit.unsaved')
  if (!meta.updatedAt) return ''
  const at = new Date(meta.updatedAt)
  const today = at.toDateString() === new Date().toDateString()
  return t('recipes.edit.savedAt', { time: d(at, today ? 'shortTime' : 'dateTime') })
})

/** API field errors at the fields of the form (`recipe.Ingredients[0].Name` → `ingredients.0.name`). */
function showFieldErrors(error: unknown): void {
  const fields = apiFieldErrors(error, {
    'content.title_required': 'title',
    'content.title_length': 'title',
    'content.slug_required': 'slug',
    'content.slug_invalid': 'slug',
    'content.slug_taken': 'slug',
    'content.slug_reserved': 'slug',
    'content.category_invalid': 'categoryId',
    'content.cover_image_invalid': 'cover',
    'content.publish_at_in_past': 'publishAt',
    'common.duplicate': 'slug',
  })
  if (fields.length > 0) {
    form.value?.setErrors(fields.map((f) => ({ name: formFieldName(f.name), message: f.message })))
  }
}

function isConflict(error: unknown): boolean {
  return error instanceof ApiError && error.response.code === 'content.concurrency_conflict'
}

const conflictOpen = ref(false)
const conflictDraft = computed(() =>
  conflictOpen.value ? JSON.stringify(state.value, null, 2) : '',
)

/** Deletes an image nothing uses any more; failures (e.g. 409 content.media_in_use) never block the recipe. */
async function discardImage(id: string): Promise<void> {
  if (!canDelete.value) return
  try {
    await api.media.remove(workspaceId.value, id)
  } catch {
    // Still used somewhere, or already gone: leave it.
  }
}

async function save(): Promise<boolean> {
  const current = state.value
  if (!current || readonly.value || busy.value) return false
  try {
    await form.value?.validate({})
  } catch {
    toast.add({ title: t('recipes.edit.fixErrors'), color: 'error', icon: 'i-lucide-circle-alert' })
    return false
  }

  saving.value = true
  try {
    // The alternative text belongs to the image (PUT media/{id}), the rest to the recipe.
    if (current.cover && current.coverAltText.trim() !== (current.cover.altText ?? '')) {
      current.cover = await api.media.updateAltText(
        workspaceId.value,
        current.cover.id,
        current.coverAltText.trim(),
      )
    }
    await api.recipes.update(
      workspaceId.value,
      recipeId.value,
      toRecipeUpdate(current, meta.version),
    )
    const fresh = await api.recipes.get(workspaceId.value, recipeId.value)
    // Keep the form (focus, open lists); take what the API normalized.
    current.slug = fresh.slug
    current.tags = [...fresh.tags]
    current.cover = fresh.coverImage
    current.coverAltText = fresh.coverImage?.altText ?? ''
    savedCoverId.value = fresh.coverImage?.id ?? null
    applyMeta(fresh)
    savedSnapshot.value = snapshot()
    const unused = [...replacedCovers].filter((id) => id !== savedCoverId.value)
    replacedCovers.clear()
    await Promise.all(unused.map(discardImage))
    return true
  } catch (error) {
    if (isConflict(error)) {
      conflictOpen.value = true
    } else {
      showFieldErrors(error)
      apiError.notify(error)
    }
    return false
  } finally {
    saving.value = false
  }
}

/** After publish or unpublish: new version and status; edits not saved yet stay unsaved. */
async function refreshMeta(): Promise<void> {
  const wasDirty = dirty.value
  const fresh = await api.recipes.get(workspaceId.value, recipeId.value)
  applyMeta(fresh)
  if (!wasDirty) {
    savedSnapshot.value = snapshot()
  }
}

async function publish(): Promise<void> {
  if (!state.value || busy.value) return
  if (dirty.value && !(await save())) return

  let at: string | null = null
  if (publishAt.value.trim() !== '') {
    if (!isFutureLocalDateTime(publishAt.value)) {
      form.value?.setErrors([{ name: 'publishAt', message: t('recipes.publish.pastDate') }])
      return
    }
    at = fromLocalDateTimeInput(publishAt.value)
  }

  publishing.value = true
  try {
    await api.recipes.publish(workspaceId.value, recipeId.value, at)
    await refreshMeta()
    toast.add({
      title: at ? t('recipes.publish.scheduledToast') : t('recipes.publish.publishedToast'),
      color: 'success',
    })
  } catch (error) {
    if (isConflict(error)) {
      conflictOpen.value = true
    } else {
      // content.recipe_incomplete: what is missing, at the fields (and listed in the SEO card).
      showFieldErrors(error)
      apiError.notify(error)
    }
  } finally {
    publishing.value = false
  }
}

const confirming = ref<'unpublish' | 'delete' | null>(null)

async function unpublish(): Promise<void> {
  confirming.value = null
  publishing.value = true
  try {
    await api.recipes.unpublish(workspaceId.value, recipeId.value)
    await refreshMeta()
    toast.add({ title: t('recipes.publish.unpublishedToast'), color: 'success' })
  } catch (error) {
    apiError.notify(error)
  } finally {
    publishing.value = false
  }
}

let leaving = false

async function removeRecipe(): Promise<void> {
  confirming.value = null
  publishing.value = true
  try {
    await api.recipes.remove(workspaceId.value, recipeId.value)
    toast.add({
      title: t('recipes.edit.deleted', { title: state.value?.title ?? '' }),
      color: 'success',
    })
    leaving = true
    await navigateTo(listPath.value)
  } catch (error) {
    apiError.notify(error)
  } finally {
    publishing.value = false
  }
}

/** Replaces the cover in the form; an image never saved on the recipe is deleted at once. */
function replaceCover(next: MediaAsset | null): void {
  const current = state.value
  if (!current) return
  const previous = current.cover
  current.cover = next
  current.coverAltText = next?.altText ?? ''
  if (previous && previous.id !== next?.id) {
    if (previous.id === savedCoverId.value) {
      replacedCovers.add(previous.id)
    } else {
      void discardImage(previous.id)
    }
  }
}

async function uploadCover(file: File): Promise<void> {
  uploading.value = true
  coverCard.value?.setProblem(null)
  try {
    const asset = await api.media.upload(workspaceId.value, file, state.value?.coverAltText)
    replaceCover(asset)
  } catch (error) {
    coverCard.value?.setProblem(apiError.describe(error))
  } finally {
    uploading.value = false
  }
}

async function reloadAfterConflict(): Promise<void> {
  conflictOpen.value = false
  leaving = false
  // By id: the slug of the address may have changed since the page was opened.
  try {
    load(await api.recipes.get(workspaceId.value, recipeId.value))
  } catch (error) {
    apiError.notify(error)
  }
}

// Unsaved changes: ask before leaving within the panel and before closing or reloading the tab.
const confirmLeave = () =>
  leaving || replacingAddress || !dirty.value || window.confirm(t('recipes.edit.leaveConfirm'))
onBeforeRouteLeave(confirmLeave)
onBeforeRouteUpdate(confirmLeave)
function onBeforeUnload(event: BeforeUnloadEvent): void {
  if (dirty.value) {
    event.preventDefault()
  }
}
onMounted(() => window.addEventListener('beforeunload', onBeforeUnload))
onBeforeUnmount(() => window.removeEventListener('beforeunload', onBeforeUnload))

// Ctrl+S (⌘S) saves, also while typing in a field.
defineShortcuts({
  meta_s: {
    usingInput: true,
    handler: () => {
      void save()
    },
  },
})

const primaryAction = computed(() => {
  if (!canPublish.value || !state.value) return null
  if (meta.status !== 'Draft') {
    return {
      label: t('recipes.publish.unpublish'),
      icon: 'i-lucide-undo-2',
      run: () => (confirming.value = 'unpublish'),
    }
  }
  return isFutureLocalDateTime(publishAt.value)
    ? { label: t('recipes.publish.schedule'), icon: 'i-lucide-calendar-clock', run: publish }
    : { label: t('recipes.publish.publish'), icon: 'i-lucide-send', run: publish }
})
const showSave = computed(() => !readonly.value)
const showPrimary = computed(
  () => primaryAction.value !== null && (meta.status !== 'Draft' || !readonly.value),
)
</script>

<template>
  <div class="flex flex-col gap-6">
    <div>
      <UBreadcrumb
        :items="[
          { label: t('recipes.title'), to: listPath },
          { label: t('recipes.edit.breadcrumb') },
        ]"
        class="mb-1"
      />
      <AppPageHeader :title="state?.title.trim() || recipe?.title || t('recipes.edit.breadcrumb')">
        <template v-if="state" #actions>
          <div class="flex flex-wrap items-center gap-2">
            <span class="text-xs text-muted" role="status" data-testid="save-state">{{
              saveState
            }}</span>
            <UButton
              v-if="blogRecipeLink"
              :to="blogRecipeLink"
              target="_blank"
              rel="noopener noreferrer"
              external
              color="neutral"
              variant="ghost"
              icon="i-lucide-external-link"
              :label="t('recipes.edit.viewOnBlog')"
              data-testid="view-on-blog"
            />
            <!-- Below md the actions are in the bar at the bottom of the screen. -->
            <div class="hidden flex-wrap items-center gap-2 md:flex">
              <UTooltip :text="t('recipes.edit.previewSoon')">
                <span tabindex="0" class="rounded-md">
                  <UButton
                    color="neutral"
                    variant="outline"
                    icon="i-lucide-eye"
                    disabled
                    :label="t('recipes.edit.preview')"
                  />
                </span>
              </UTooltip>
              <UButton
                v-if="showSave"
                color="neutral"
                variant="outline"
                icon="i-lucide-save"
                :loading="saving"
                :disabled="busy && !saving"
                :label="t('recipes.edit.save')"
                @click="save"
              />
              <UButton
                v-if="primaryAction && showPrimary"
                :color="meta.status === 'Draft' ? 'primary' : 'neutral'"
                :variant="meta.status === 'Draft' ? 'solid' : 'outline'"
                :icon="primaryAction.icon"
                :loading="publishing"
                :disabled="busy && !publishing"
                :label="primaryAction.label"
                @click="primaryAction.run"
              />
            </div>
          </div>
        </template>
      </AppPageHeader>
    </div>

    <div
      v-if="status === 'pending' && !state"
      class="grid gap-5 lg:grid-cols-[minmax(0,2fr)_minmax(300px,1fr)]"
    >
      <USkeleton class="h-96 rounded-lg" />
      <USkeleton class="h-96 rounded-lg" />
    </div>
    <UAlert
      v-else-if="!state"
      color="error"
      variant="subtle"
      :title="
        loadError instanceof ApiError && loadError.status === 404
          ? t('recipes.edit.notFound')
          : t('recipes.edit.loadFailed')
      "
    />

    <template v-else>
      <UAlert
        v-if="readonlyReason"
        color="info"
        variant="subtle"
        icon="i-lucide-lock"
        :title="
          readonlyReason === 'viewer'
            ? t('recipes.edit.readonlyViewer')
            : t('recipes.edit.readonlyPublished')
        "
      />

      <UForm
        ref="form"
        :schema="schema"
        :state="state"
        :disabled="readonly"
        :validate-on="['blur', 'change']"
        class="grid items-start gap-5 lg:grid-cols-[minmax(0,2fr)_minmax(300px,1fr)]"
        @submit="save"
      >
        <div class="flex min-w-0 flex-col gap-5">
          <RecipeBasicsCard v-model="state" :categories="categories" :disabled="readonly" />
          <RecipeIngredientsCard v-model="state" :disabled="readonly" />
          <RecipeStepsCard v-model="state" :disabled="readonly" />
          <RecipeTipCard v-model="state" />
        </div>
        <div class="flex min-w-0 flex-col gap-5">
          <RecipePublishCard
            v-model:publish-at="publishAt"
            :status="meta.status"
            :published-at="meta.publishedAt"
            :can-publish="canPublish"
            :can-delete="canDelete"
            :busy="busy"
            @publish="publish"
            @remove="confirming = 'delete'"
          />
          <RecipeCoverCard
            ref="coverCard"
            v-model="state"
            :uploading="uploading"
            :disabled="readonly"
            :can-upload="canCreate"
            @upload="uploadCover"
            @remove="replaceCover(null)"
          />
          <RecipeSeoCard v-model="state" :workspace-slug="workspaceSlug" :missing="missing" />
        </div>
      </UForm>
    </template>

    <!--
      Phone: Save and Publish stick to the bottom edge (above the iPhone home indicator). The bar stays in the
      flow at the end of the page, so scrolled to the end it sits below the last card instead of covering it.
    -->
    <div
      v-if="state && (showSave || showPrimary)"
      data-testid="mobile-actions"
      class="sticky -bottom-5 z-10 -mx-5 -mb-5 flex gap-2 border-t border-default bg-default px-4 pt-3 pb-[calc(0.75rem+env(safe-area-inset-bottom))] sm:-bottom-12 sm:-mx-8 sm:-mb-12 sm:px-8 md:hidden"
    >
      <UButton
        v-if="showSave"
        color="neutral"
        variant="outline"
        icon="i-lucide-save"
        class="flex-1 justify-center"
        :loading="saving"
        :disabled="busy && !saving"
        :label="t('recipes.edit.save')"
        @click="save"
      />
      <UButton
        v-if="primaryAction && showPrimary"
        :color="meta.status === 'Draft' ? 'primary' : 'neutral'"
        :variant="meta.status === 'Draft' ? 'solid' : 'outline'"
        :icon="primaryAction.icon"
        class="flex-1 justify-center"
        :loading="publishing"
        :disabled="busy && !publishing"
        :label="primaryAction.label"
        @click="primaryAction.run"
      />
    </div>

    <RecipeConflictModal
      v-model:open="conflictOpen"
      :draft="conflictDraft"
      @reload="reloadAfterConflict"
    />

    <UModal
      :open="confirming !== null"
      :title="
        confirming === 'delete'
          ? t('recipes.edit.deleteTitle')
          : t('recipes.publish.unpublishTitle')
      "
      :description="
        confirming === 'delete'
          ? t('recipes.edit.deleteConfirm')
          : t('recipes.publish.unpublishConfirm')
      "
      @update:open="(open) => !open && (confirming = null)"
    >
      <template #footer>
        <div class="flex w-full justify-end gap-2">
          <UButton
            color="neutral"
            variant="outline"
            :label="t('common.cancel')"
            @click="confirming = null"
          />
          <UButton
            v-if="confirming === 'delete'"
            color="error"
            icon="i-lucide-trash-2"
            :label="t('recipes.publish.delete')"
            @click="removeRecipe"
          />
          <UButton
            v-else
            icon="i-lucide-undo-2"
            :label="t('recipes.publish.unpublish')"
            @click="unpublish"
          />
        </div>
      </template>
    </UModal>
  </div>
</template>
