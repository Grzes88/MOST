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
        header: 'h-auto px-4 pt-6 pb-2',
        body: 'px-3.5',
      }"
    >
      <template #header="{ collapsed }">
        <NuxtLink to="/operator/workspaces" class="flex flex-col gap-0.5 px-2.5 text-white">
          <span class="font-display text-xl font-bold">
            {{ collapsed ? t('shell.title') : t('shell.operatorTitle') }}
          </span>
          <span
            v-if="!collapsed"
            class="text-xs font-semibold tracking-[0.06em] text-operator-accent"
          >
            {{ t('shell.operatorBadge') }}
          </span>
        </NuxtLink>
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
