<script setup lang="ts">
definePageMeta({ name: 'blog.about' })
const { t } = useI18n()
</script>

<template>
  <SiteMarkdownPage kind="about" :title="t('pages.aboutTitle')" :path="useMostLink('blog.about')" />
</template>
