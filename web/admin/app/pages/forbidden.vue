<script setup lang="ts">
definePageMeta({ layout: 'auth' })

const { t } = useI18n()
</script>

<template>
  <UCard class="w-full max-w-md">
    <UEmpty
      variant="naked"
      icon="i-lucide-shield-x"
      :title="t('errors.forbidden')"
      :description="t('errors.forbiddenHint')"
      :actions="[{ label: t('common.backToStart'), to: '/', icon: 'i-lucide-arrow-left' }]"
    />
  </UCard>
</template>
