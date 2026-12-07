<script setup lang="ts">
import type { ContentCategory, Difficulty } from '~/utils/api/types'
import { difficulties } from '~/utils/api/types'
import type { RecipeFormState } from '../../utils/recipeForm'

const state = defineModel<RecipeFormState>({ required: true })
defineProps<{ categories: ContentCategory[]; disabled?: boolean }>()

const { t } = useI18n()

const difficultyLabels = computed<Record<Difficulty, string>>(() => ({
  Easy: t('recipes.difficulty.easy'),
  Medium: t('recipes.difficulty.medium'),
  Hard: t('recipes.difficulty.hard'),
}))
const difficultyItems = computed(() =>
  difficulties.map((value) => ({ value, label: difficultyLabels.value[value] })),
)
const numberUi = { base: 'min-h-11' }
/** Shown as e.g. "30 min" in the field (Intl unit format). */
const minutes: Intl.NumberFormatOptions = { style: 'unit', unit: 'minute', unitDisplay: 'short' }
</script>

<template>
  <UCard :ui="{ header: 'text-[17px]' }">
    <template #header>{{ t('recipes.basics.title') }}</template>
    <div class="flex flex-col gap-4">
      <UFormField :label="t('recipes.fields.title')" name="title" required>
        <UInput v-model="state.title" class="w-full" />
      </UFormField>

      <UFormField
        :label="t('recipes.fields.summary')"
        name="summary"
        :hint="`${state.summary.length}/${recipeLimits.summaryMax}`"
      >
        <UTextarea v-model="state.summary" :rows="2" autoresize class="w-full" />
      </UFormField>

      <div class="grid grid-cols-2 gap-4 md:grid-cols-[1.4fr_1fr_1fr_1fr_1.2fr]">
        <UFormField
          :label="t('recipes.fields.category')"
          name="categoryId"
          class="col-span-2 md:col-span-1"
        >
          <USelect
            v-model="state.categoryId"
            :items="categories.map((c) => ({ value: c.id, label: c.name }))"
            :placeholder="t('recipes.fields.categoryPlaceholder')"
            class="w-full"
          />
        </UFormField>
        <UFormField :label="t('recipes.fields.prepMinutes')" name="prepMinutes">
          <UInputNumber
            v-model="state.prepMinutes"
            :min="0"
            :max="recipeLimits.prepMax"
            :increment="false"
            :decrement="false"
            :ui="numberUi"
            class="w-full"
            :format-options="minutes"
          />
        </UFormField>
        <UFormField :label="t('recipes.fields.cookMinutes')" name="cookMinutes">
          <UInputNumber
            v-model="state.cookMinutes"
            :min="0"
            :max="recipeLimits.cookMax"
            :increment="false"
            :decrement="false"
            :ui="numberUi"
            class="w-full"
            :format-options="minutes"
          />
        </UFormField>
        <UFormField :label="t('recipes.fields.servings')" name="servings">
          <UInputNumber
            v-model="state.servings"
            :min="recipeLimits.servingsMin"
            :max="recipeLimits.servingsMax"
            :increment="false"
            :decrement="false"
            :ui="numberUi"
            class="w-full"
          />
        </UFormField>
        <UFormField :label="t('recipes.fields.difficulty')" name="difficulty">
          <USelect
            v-model="state.difficulty"
            :items="difficultyItems"
            :placeholder="t('recipes.fields.difficultyPlaceholder')"
            class="w-full"
          />
        </UFormField>
      </div>

      <UFormField :label="t('recipes.fields.tags')" name="tags">
        <RecipeTagsInput v-model="state.tags" :disabled="disabled" />
      </UFormField>
    </div>
  </UCard>
</template>
