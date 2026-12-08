<script setup lang="ts">
import type { NuxtError } from '#app'

const props = defineProps<{ error: NuxtError }>()
const { t } = useI18n()

const notFound = computed(() => props.error.statusCode === 404)
</script>

<template>
  <UApp>
    <main class="flex min-h-svh items-center justify-center bg-page px-4">
      <UCard class="w-full max-w-md">
        <UEmpty
          variant="naked"
          :icon="notFound ? 'i-lucide-map-pin-off' : 'i-lucide-triangle-alert'"
          :title="notFound ? t('errors.notFound') : t('errors.unexpected')"
          :actions="[
            {
              label: t('common.backToStart'),
              icon: 'i-lucide-arrow-left',
              onClick: () => clearError({ redirect: useMostLink('home') }),
            },
          ]"
        />
      </UCard>
    </main>
  </UApp>
</template>
