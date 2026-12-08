<script setup lang="ts">
/** Workspace panel: dark sidebar (workspace name, menu of the layers) + top bar + page on the warm background. */
const { t } = useI18n()
const workspace = useWorkspaceStore()
const { sections } = useNavigation('workspace')
const brandLink = computed(() =>
  workspace.current
    ? useMostLink('workspace.overview', { workspace: workspace.current.workspaceSlug })
    : useMostLink('home'),
)
</script>

<template>
  <UDashboardGroup storage="local" storage-key="most-panel" unit="px">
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
        root: 'border-e-0 bg-sidebar text-white',
        content: 'bg-sidebar text-white divide-white/10',
        // 14 px each side: the 36 px square sits centred in the collapsed 64 px, above the menu icons.
        header: 'h-auto px-3.5 pt-6 pb-2',
        body: 'px-3.5',
        footer: 'px-3.5 pb-5',
      }"
    >
      <template #header="{ collapsed }">
        <AppSidebarBrand
          :name="workspace.current?.workspaceName ?? t('shell.title')"
          :subtitle="t('shell.admin')"
          :to="brandLink"
          :collapsed="collapsed"
        />
      </template>

      <template #default="{ collapsed }">
        <AppSidebarMenu
          v-if="workspace.current"
          :sections="sections"
          :collapsed="collapsed"
          :label="t('shell.workspaceMenu')"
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
