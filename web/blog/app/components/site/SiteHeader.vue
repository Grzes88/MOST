<script setup lang="ts">
import type { SiteView } from '~~/lib/blog/view'

defineProps<{ site: SiteView }>()
defineEmits<{ openMenu: [] }>()

const { t } = useI18n()
const links = {
  home: useMostLink('blog.home'),
  recipes: useMostLink('blog.recipes'),
  about: useMostLink('blog.about'),
  search: useMostLink('blog.search'),
}
</script>

<template>
  <header class="border-b border-line bg-page">
    <div class="mx-auto flex max-w-6xl items-center gap-6 px-4 py-2.5 sm:px-8 lg:py-4">
      <NuxtLink :to="links.home" class="min-w-0 flex-1 lg:flex-none">
        <span class="block truncate text-xl font-bold leading-tight tracking-tight lg:text-2xl">
          {{ site.name }}
        </span>
        <span v-if="site.tagline" class="block truncate text-xs text-muted lg:text-sm">
          {{ site.tagline }}
        </span>
      </NuxtLink>

      <nav :aria-label="t('site.nav.label')" class="hidden flex-1 lg:block">
        <ul class="flex items-center gap-1 text-sm font-medium">
          <li>
            <NuxtLink :to="links.recipes" class="rounded-md px-3 py-2 hover:bg-soft">
              {{ t('site.nav.recipes') }}
            </NuxtLink>
          </li>
          <li>
            <button
              type="button"
              class="cursor-pointer rounded-md px-3 py-2 hover:bg-soft"
              aria-haspopup="dialog"
              @click="$emit('openMenu')"
            >
              {{ t('site.nav.categories') }}
            </button>
          </li>
          <li v-if="site.hasAbout">
            <NuxtLink :to="links.about" class="rounded-md px-3 py-2 hover:bg-soft">
              {{ t('site.nav.about') }}
            </NuxtLink>
          </li>
        </ul>
      </nav>

      <div class="flex items-center gap-1">
        <NuxtLink
          :to="links.search"
          class="grid size-11 place-items-center rounded-md hover:bg-soft"
          :aria-label="t('site.search')"
        >
          <BlogIcon name="search" class="size-5" />
        </NuxtLink>
        <button
          type="button"
          class="grid size-11 cursor-pointer place-items-center rounded-md hover:bg-soft lg:hidden"
          aria-haspopup="dialog"
          :aria-label="t('site.openMenu')"
          @click="$emit('openMenu')"
        >
          <BlogIcon name="menu" class="size-6" />
        </button>
      </div>
    </div>
  </header>
</template>
