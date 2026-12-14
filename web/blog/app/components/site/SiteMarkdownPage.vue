<script setup lang="ts">
// "O blogu" and the privacy policy: Markdown from the blog settings, rendered by the MOST parser (web/shared/markdown)
// into elements, never as HTML.
const props = defineProps<{ kind: 'about' | 'privacy'; title: string; path: string }>()
const text = await useBlogPage(`text:${props.kind}`, (blog) => blog.text(props.kind))

useBlogSeo({ title: props.title, description: null, path: props.path })
</script>

<template>
  <div class="mx-auto max-w-3xl px-4 pt-6 sm:px-8 lg:pt-10">
    <h1 class="text-3xl font-bold lg:text-4xl">{{ title }}</h1>
    <MostMarkdown :source="text" class="markdown mt-6" />
  </div>
</template>
