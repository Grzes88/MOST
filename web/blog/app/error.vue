<script setup lang="ts">
// 404 and any other error: a page that needs no blog data (it is also the static 404.html of the host).
import type { NuxtError } from '#app'

const props = defineProps<{ error: NuxtError }>()
const { t } = useI18n()
const notFound = computed(() => props.error.statusCode === 404)

useHead({ title: () => (notFound.value ? t('site.notFound.title') : t('site.error.title')) })
useSeoMeta({ robots: 'noindex' })
</script>

<template>
  <main id="tresc" class="mx-auto flex min-h-dvh max-w-xl flex-col justify-center gap-4 px-4 py-12">
    <h1 class="text-3xl font-bold">
      {{ notFound ? t('site.notFound.title') : t('site.error.title') }}
    </h1>
    <p class="text-lg text-muted">
      {{ notFound ? t('site.notFound.text') : t('site.error.text') }}
    </p>
    <div class="flex flex-col gap-2 sm:flex-row">
      <a
        :href="useMostLink('blog.home')"
        class="flex min-h-12 items-center justify-center rounded-lg bg-brand px-5 font-semibold text-white"
      >
        {{ t('site.notFound.home') }}
      </a>
      <a
        :href="useMostLink('blog.search')"
        class="flex min-h-12 items-center justify-center rounded-lg border border-line-strong px-5 font-semibold"
      >
        {{ t('site.notFound.search') }}
      </a>
    </div>
  </main>
</template>
