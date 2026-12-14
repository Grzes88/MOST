<script setup lang="ts">
definePageMeta({ name: 'blog.recipesPage' })
const page = usePageNumber()
</script>

<template>
  <ListAllRecipes :page="page" />
</template>
