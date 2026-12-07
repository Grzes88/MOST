<script setup lang="ts">
import type { RecipeFormState } from '../../utils/recipeForm'

const state = defineModel<RecipeFormState>({ required: true })

const { t } = useI18n()
</script>

<template>
  <UCard :ui="{ header: 'text-[17px]' }">
    <template #header>{{ t('recipes.tip.title') }}</template>
    <UFormField
      name="tip"
      :hint="`${state.tip.length}/${recipeLimits.tipMax}`"
      :help="t('recipes.tip.help')"
    >
      <UTextarea
        v-model="state.tip"
        :rows="3"
        autoresize
        class="w-full"
        :aria-label="t('recipes.tip.title')"
        :placeholder="t('recipes.tip.placeholder')"
      />
    </UFormField>
  </UCard>
</template>
