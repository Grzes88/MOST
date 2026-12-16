<script setup lang="ts">
// The menu drawer (mock-up 390 Menu): all recipes, categories with their recipe counts, "O blogu", social links.
// A native modal <dialog>: focus stays inside, Escape closes it, focus returns to the button that opened it.
import type { CategoryView, SiteView } from '~~/lib/blog/view'

defineProps<{ site: SiteView; categories: CategoryView[] }>()

const { t } = useI18n()
const dialog = useTemplateRef('dialog')
const route = useRoute()

function open(): void {
  dialog.value?.showModal()
}

function close(): void {
  dialog.value?.close()
}

/** A click on the backdrop (outside the panel) closes the drawer. */
function onClick(event: MouseEvent): void {
  if (event.target === dialog.value) close()
}

watch(() => route.fullPath, close)

defineExpose({ open, close })
</script>

<template>
  <dialog
    ref="dialog"
    class="m-0 ms-auto h-dvh max-h-none w-full max-w-none bg-transparent p-0 backdrop:bg-ink/40 sm:max-w-sm"
    :aria-label="t('site.nav.label')"
    @click="onClick"
  >
    <div class="flex h-full flex-col bg-page">
      <div class="flex items-center justify-between border-b border-line px-4 py-2.5">
        <p class="truncate text-xl font-bold">{{ site.name }}</p>
        <button
          type="button"
          class="grid size-11 cursor-pointer place-items-center rounded-md hover:bg-soft"
          :aria-label="t('site.closeMenu')"
          @click="close"
        >
          <BlogIcon name="x" class="size-6" />
        </button>
      </div>

      <nav class="flex-1 overflow-y-auto px-4" :aria-label="t('site.nav.label')">
        <NuxtLink
          :to="useMostLink('blog.recipes')"
          class="block border-b border-line py-4 text-xl font-bold"
        >
          {{ t('site.menu.allRecipes') }}
        </NuxtLink>
        <template v-if="categories.length">
          <h2 class="pt-5 pb-1 text-xs font-semibold tracking-wider text-muted uppercase">
            {{ t('site.menu.categories') }}
          </h2>
          <ul>
            <li v-for="category in categories" :key="category.slug">
              <NuxtLink
                :to="useMostLink('blog.category', { slug: category.slug })"
                class="flex min-h-12 items-center justify-between gap-4 border-b border-line text-lg"
              >
                <span class="min-w-0 truncate">{{ category.name }}</span>
                <span class="text-sm text-muted">
                  <span aria-hidden="true">{{ category.count }}</span>
                  <span class="sr-only">{{ t('site.menu.count', category.count) }}</span>
                </span>
              </NuxtLink>
            </li>
          </ul>
        </template>
        <NuxtLink
          v-if="site.hasAbout"
          :to="useMostLink('blog.about')"
          class="mt-4 block border-b border-line py-4 text-lg font-semibold"
        >
          {{ t('site.nav.about') }}
        </NuxtLink>
      </nav>

      <ul v-if="site.social.length" class="grid grid-cols-2 gap-2 border-t border-line p-4">
        <li v-for="link in site.social" :key="link.network">
          <SiteSocialLink
            :network="link.network"
            :url="link.url"
            class="flex min-h-12 items-center justify-center rounded-lg border border-line-strong font-medium hover:bg-soft"
          />
        </li>
      </ul>
    </div>
  </dialog>
</template>
