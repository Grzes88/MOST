<script setup lang="ts">
// The Categories tab of the recipes page has its own address (/{przestrzen}/kategorie); the page is the same.
import RecipesPage from './recipes/index.vue'

definePageMeta({ name: 'content.categories', permission: { area: 'Content', action: 'View' } })
</script>

<template>
  <RecipesPage />
</template>
