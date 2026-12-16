<script setup lang="ts">
definePageMeta({ name: 'blog.privacy' })
const { t } = useI18n()
</script>

<template>
  <SiteMarkdownPage
    kind="privacy"
    :title="t('pages.privacyTitle')"
    :path="useMostLink('blog.privacy')"
  />
</template>
