<script setup lang="ts">
definePageMeta({ name: 'blog.recipes' })
</script>

<template>
  <ListAllRecipes :page="1" />
</template>
