<script setup lang="ts">
import type { MissingField, RecipeFormState } from '../../utils/recipeForm'

// Address, SEO title and description, a preview of the Google result and the publication checklist.
const state = defineModel<RecipeFormState>({ required: true })
const props = defineProps<{
  /** Until the blog launches (spec 006) the example address is <workspace>.goodpages.eu. */
  workspaceSlug: string
  missing: MissingField[]
}>()

const { t } = useI18n()

const host = computed(() => `${props.workspaceSlug || 'blog'}.goodpages.eu`)
const previewTitle = computed(
  () =>
    state.value.seoTitle.trim() ||
    t('recipes.seo.titleSuffix', { title: state.value.title.trim() }),
)
const previewDescription = computed(
  () =>
    state.value.seoDescription.trim() ||
    state.value.summary.trim() ||
    t('recipes.seo.noDescription'),
)

const missingLabels = computed<Record<MissingField, string>>(() => ({
  title: t('recipes.missing.title'),
  summary: t('recipes.missing.summary'),
  categoryId: t('recipes.missing.categoryId'),
  servings: t('recipes.missing.servings'),
  ingredients: t('recipes.missing.ingredients'),
  steps: t('recipes.missing.steps'),
  cover: t('recipes.missing.cover'),
  coverAltText: t('recipes.missing.coverAltText'),
}))
</script>

<template>
  <UCard :ui="{ header: 'text-[17px]' }">
    <template #header>{{ t('recipes.seo.title') }}</template>
    <div class="flex flex-col gap-4">
      <div class="rounded-md bg-elevated p-3" :aria-label="t('recipes.seo.preview')" role="group">
        <p class="truncate text-xs text-muted">
          {{ t('recipes.seo.url', { host, slug: state.slug }) }}
        </p>
        <p class="truncate text-[17px] leading-snug text-serp">{{ previewTitle }}</p>
        <p class="line-clamp-2 text-[13px] text-muted">{{ previewDescription }}</p>
      </div>

      <p
        v-if="missing.length === 0"
        class="flex items-center gap-1.5 text-sm font-medium text-success"
      >
        <UIcon name="i-lucide-check" class="size-4" />
        {{ t('recipes.seo.complete') }}
      </p>
      <div v-else class="text-sm" role="status">
        <p class="font-medium text-highlighted">{{ t('recipes.seo.incomplete') }}</p>
        <ul class="mt-1 list-disc ps-5 text-muted">
          <li v-for="field in missing" :key="field">{{ missingLabels[field] }}</li>
        </ul>
      </div>

      <UFormField :label="t('recipes.fields.slug')" name="slug" :help="t('recipes.seo.slugHelp')">
        <!-- The prefix sits beside the input, not over it: its width differs per language. -->
        <div class="flex w-full items-center gap-1">
          <span class="shrink-0 text-sm text-muted">{{ t('recipes.seo.slugPrefix') }}</span>
          <UInput v-model="state.slug" class="min-w-0 flex-1" />
        </div>
      </UFormField>
      <UFormField
        :label="t('recipes.fields.seoTitle')"
        name="seoTitle"
        :hint="`${state.seoTitle.length}/${recipeLimits.seoTitleMax}`"
      >
        <UInput v-model="state.seoTitle" class="w-full" :placeholder="state.title" />
      </UFormField>
      <UFormField
        :label="t('recipes.fields.seoDescription')"
        name="seoDescription"
        :hint="`${state.seoDescription.length}/${recipeLimits.seoDescriptionMax}`"
      >
        <UTextarea
          v-model="state.seoDescription"
          :rows="3"
          autoresize
          class="w-full"
          :placeholder="state.summary"
        />
      </UFormField>
    </div>
  </UCard>
</template>
