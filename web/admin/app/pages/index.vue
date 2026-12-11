<script setup lang="ts">
definePageMeta({ name: 'home' })

// The middleware sends users with a workspace straight into it, and the operator to the Operator Center;
// this page is what is left: signed in without any workspace.
const { t } = useI18n()
const session = useSessionStore()
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader :title="t('start.greeting', { name: session.me?.displayName ?? '' })" />
    <UCard>
      <UEmpty
        icon="i-lucide-layout-grid"
        :title="t('start.noWorkspaces')"
        :description="t('start.hint')"
      />
    </UCard>
  </div>
</template>
