<script setup lang="ts">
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

    <div class="grid grid-cols-[repeat(auto-fill,minmax(260px,1fr))] gap-4">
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
