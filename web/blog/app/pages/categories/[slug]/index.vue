<script setup lang="ts">
definePageMeta({ name: 'blog.category' })
const slug = String(useRoute().params.slug)
</script>

<template>
  <ListCategory :slug="slug" :page="1" />
</template>
