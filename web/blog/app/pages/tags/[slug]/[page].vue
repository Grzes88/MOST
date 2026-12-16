<script setup lang="ts">
definePageMeta({ name: 'blog.tagPage' })
const slug = String(useRoute().params.slug)
const page = usePageNumber()
</script>

<template>
  <ListTag :slug="slug" :page="page" />
</template>
