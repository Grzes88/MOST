<script setup lang="ts">
// Footer of every page (mock-up 390 Glowna): blog name, "O blogu", privacy policy, contact, social links set in the
// blog settings only, copyright.
import type { SiteView } from '~~/lib/blog/view'

defineProps<{ site: SiteView; year: number }>()
const { t } = useI18n()
</script>

<template>
  <footer class="mt-12 border-t border-line" :aria-label="t('site.footer.label')">
    <div
      class="mx-auto grid max-w-6xl gap-6 px-4 py-8 sm:px-8 lg:grid-cols-[1fr_auto] lg:items-start"
    >
      <div class="flex flex-col gap-4">
        <p class="text-xl font-bold">{{ site.name }}</p>
        <ul
          class="flex flex-col gap-3 text-brand underline underline-offset-4 lg:flex-row lg:gap-6"
        >
          <li v-if="site.hasAbout">
            <NuxtLink :to="useMostLink('blog.about')" class="inline-block py-1">
              {{ t('site.nav.about') }}
            </NuxtLink>
          </li>
          <li v-if="site.hasPrivacy">
            <NuxtLink :to="useMostLink('blog.privacy')" class="inline-block py-1">
              {{ t('site.footer.privacy') }}
            </NuxtLink>
          </li>
          <li v-if="site.contactEmail">
            <a :href="`mailto:${site.contactEmail}`" class="inline-block py-1">
              {{ t('site.footer.contact') }}
            </a>
          </li>
        </ul>
        <ul
          v-if="site.social.length"
          class="flex flex-wrap gap-x-6 gap-y-2 text-brand underline underline-offset-4"
          :aria-label="t('site.footer.social')"
        >
          <li v-for="link in site.social" :key="link.network">
            <SiteSocialLink :network="link.network" :url="link.url" class="inline-block py-1" />
          </li>
        </ul>
      </div>
      <p class="text-sm text-muted lg:self-end">
        {{ t('site.footer.copyright', { year, name: site.name }) }}
      </p>
    </div>
  </footer>
</template>
