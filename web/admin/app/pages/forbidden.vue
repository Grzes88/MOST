<script setup lang="ts">
definePageMeta({ name: 'auth.forbidden', layout: 'auth' })

const { t } = useI18n()
</script>

<template>
  <UCard class="w-full max-w-md">
    <UEmpty
      variant="naked"
      icon="i-lucide-shield-x"
      :title="t('errors.forbidden')"
      :description="t('errors.forbiddenHint')"
      :actions="[
        { label: t('common.backToStart'), to: useMostLink('home'), icon: 'i-lucide-arrow-left' },
      ]"
    />
  </UCard>
</template>
