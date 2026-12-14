<script setup lang="ts">
definePageMeta({ name: 'blog.tag' })
const slug = String(useRoute().params.slug)
</script>

<template>
  <ListTag :slug="slug" :page="1" />
</template>
