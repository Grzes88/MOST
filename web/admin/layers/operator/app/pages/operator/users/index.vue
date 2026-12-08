<script setup lang="ts">
definePageMeta({ name: 'operator.users', layout: 'operator', operator: true })

const { t } = useI18n()
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader :title="t('operator.users.title')" :description="t('operator.users.subtitle')">
      <template #actions>
        <UButton
          :to="useMostLink('operator.userNew')"
          icon="i-lucide-plus"
          :label="t('operator.users.new')"
        />
      </template>
    </AppPageHeader>
    <UCard>
      <UEmpty
        variant="naked"
        icon="i-lucide-users"
        :title="t('operator.users.listLater')"
        :description="t('operator.users.listLaterHint')"
      />
    </UCard>
  </div>
</template>
