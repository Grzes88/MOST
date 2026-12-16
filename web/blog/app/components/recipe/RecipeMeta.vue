<script setup lang="ts">
// "90 min · 4 porcje" under a recipe card.
defineProps<{ totalMinutes: number | null; servings: number | null }>()
const { t } = useI18n()
</script>

<template>
  <p class="text-sm text-muted">
    <template v-if="totalMinutes">{{ t('recipe.minutes', { count: totalMinutes }) }}</template>
    <template v-if="totalMinutes && servings">{{ t('recipe.separator') }}</template>
    <template v-if="servings">{{ t('recipe.servings', servings) }}</template>
  </p>
</template>
