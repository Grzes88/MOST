<script setup lang="ts">
/** Workspace panel: dark sidebar (workspace name, menu of the layers) + top bar + page on the warm background. */
const { t } = useI18n()
const workspace = useWorkspaceStore()
const { sections } = useNavigation('workspace')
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
        header: 'h-auto px-4 pt-6 pb-2',
        body: 'px-3.5',
        footer: 'px-3.5 pb-5',
      }"
    >
      <template #header="{ collapsed }">
        <NuxtLink
          :to="workspace.current ? `/w/${workspace.current.workspaceId}` : '/'"
          class="flex min-w-0 flex-col gap-0.5 px-2.5 text-white"
        >
          <span v-if="collapsed" class="font-display text-xl font-bold">{{
            t('shell.title')
          }}</span>
          <template v-else>
            <span class="line-clamp-2 font-display text-xl leading-tight font-bold break-words">
              {{ workspace.current?.workspaceName ?? t('shell.title') }}
            </span>
            <span class="text-xs font-semibold tracking-[0.06em] text-operator-accent">
              {{ t('shell.admin') }}
            </span>
          </template>
        </NuxtLink>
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
