<script setup lang="ts">
/** Operator Center: darker sidebar with menu sections + the same top bar as the workspace panel. */
const { t } = useI18n()
const { sections } = useNavigation('operator')
</script>

<template>
  <UDashboardGroup storage="local" storage-key="most-operator" unit="px">
    <UDashboardSidebar
      collapsible
      :default-size="236"
      :min-size="200"
      :max-size="320"
      :collapsed-size="64"
      toggle-side="right"
      :toggle="{
        color: 'neutral',
        variant: 'ghost',
        class: 'text-white hover:bg-white/10 hover:text-white',
      }"
      :ui="{
        root: 'border-e-0 bg-operator text-white',
        content: 'bg-operator text-white divide-white/10',
        // 14 px each side: the 36 px square sits centred in the collapsed 64 px, above the menu icons.
        header: 'h-auto px-3.5 pt-6 pb-2',
        body: 'px-3.5',
      }"
    >
      <template #header="{ collapsed }">
        <AppSidebarBrand
          :name="t('shell.operatorTitle')"
          :letter="t('shell.operatorLetter')"
          :to="useMostLink('operator.workspaces')"
          :collapsed="collapsed"
        />
      </template>

      <template #default="{ collapsed }">
        <AppSidebarMenu
          :sections="sections"
          :collapsed="collapsed"
          :label="t('shell.operatorMenu')"
          tone="operator"
        />
      </template>
    </UDashboardSidebar>

    <UDashboardPanel :ui="{ body: 'bg-page gap-6 p-5 sm:gap-6 sm:px-8 sm:pt-7 sm:pb-12' }">
      <template #header>
        <AppTopBar />
      </template>
      <template #body>
        <slot />
      </template>
    </UDashboardPanel>
  </UDashboardGroup>
</template>
