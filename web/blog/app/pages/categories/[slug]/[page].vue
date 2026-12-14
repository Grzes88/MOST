<script setup lang="ts">
definePageMeta({ name: 'blog.categoryPage' })
const slug = String(useRoute().params.slug)
const page = usePageNumber()
</script>

<template>
  <ListCategory :slug="slug" :page="page" />
</template>
