<script setup lang="ts">
definePageMeta({ name: 'workspace.overview' })

const { t } = useI18n()
const roleLabel = useRoleLabel()
const session = useSessionStore()
const workspace = useWorkspaceStore()
const { items } = useNavigation('workspace')

const current = computed(() => workspace.current)
const suspended = computed(
  () =>
    session.me?.workspaces.find((w) => w.id === current.value?.workspaceId)?.isSuspended ?? false,
)
/** Shortcuts to the modules available in this workspace (everything in the menu but the overview). */
const shortcuts = computed(() => items.value.filter((item) => !item.exact))
/** Cards of the modules (most.overview), rendered by the name of their global component. */
const widgets = useOverviewWidgets()
</script>

<template>
  <div v-if="current" class="flex flex-col gap-6">
    <AppPageHeader
      :title="t('workspace.overview.title')"
      :description="
        session.isOperator
          ? t('workspace.overview.operatorView')
          : t('workspace.overview.yourRole', { role: roleLabel(current.role) })
      "
    />

    <UAlert
      v-if="suspended"
      color="warning"
      variant="subtle"
      icon="i-lucide-pause-circle"
      :title="t('workspace.overview.suspended')"
    />

    <div
      v-if="widgets.length > 0"
      class="grid grid-cols-[repeat(auto-fill,minmax(min(320px,100%),1fr))] gap-4"
    >
      <!-- A string resolves a globally registered component (components/global/ of a layer). -->
      <component :is="widget.component" v-for="widget in widgets" :key="widget.id" />
    </div>

    <div class="grid grid-cols-[repeat(auto-fill,minmax(min(260px,100%),1fr))] gap-4">
      <WorkspaceShortcutCard
        v-for="item in shortcuts"
        :key="String(item.to)"
        :title="item.label ?? ''"
        :description="item.description"
        :icon="item.icon"
        :to="String(item.to)"
      />
    </div>
    <UCard v-if="shortcuts.length === 0">
      <UEmpty icon="i-lucide-layout-grid" :title="t('workspace.overview.empty')" />
    </UCard>
  </div>
</template>
