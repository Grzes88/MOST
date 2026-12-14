<script setup lang="ts">
import type { Crumb } from '~~/lib/blog/jsonld'

defineProps<{ crumbs: Crumb[] }>()
const { t } = useI18n()
</script>

<template>
  <nav :aria-label="t('recipe.breadcrumbs')" class="text-sm">
    <ol class="flex flex-wrap items-center gap-x-1.5 text-muted">
      <li
        v-for="(crumb, index) in crumbs"
        :key="crumb.path"
        class="flex min-w-0 items-center gap-1.5"
      >
        <span v-if="index > 0" aria-hidden="true" class="before:content-['›']" />
        <NuxtLink
          v-if="index < crumbs.length - 1"
          :to="crumb.path"
          class="text-brand underline underline-offset-2"
        >
          {{ crumb.name }}
        </NuxtLink>
        <span v-else aria-current="page" class="truncate">{{ crumb.name }}</span>
      </li>
    </ol>
  </nav>
</template>
