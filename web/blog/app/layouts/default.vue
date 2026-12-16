<script setup lang="ts">
// Every page of the blog except search: header, menu drawer, footer (mock-ups 390 Glowna / Menu, desktop Main).
const { t } = useI18n()
const layout = await useBlogPage('layout', (blog) => blog.layout())
const menu = useTemplateRef('menu')

useHead({
  titleTemplate: (title) =>
    title ? `${title} · ${layout.value.site.name}` : layout.value.site.name,
})
</script>

<template>
  <div class="flex min-h-dvh flex-col">
    <a
      href="#tresc"
      class="sr-only z-50 rounded-md bg-brand px-4 py-2 text-white focus:not-sr-only focus:fixed focus:start-4 focus:top-4"
    >
      {{ t('site.skipToContent') }}
    </a>
    <SiteHeader :site="layout.site" class="print-hide" @open-menu="menu?.open()" />
    <main id="tresc" class="flex-1">
      <slot />
    </main>
    <SiteFooter :site="layout.site" :year="layout.year" class="print-hide" />
    <SiteMenu ref="menu" :site="layout.site" :categories="layout.categories" />
  </div>
</template>
