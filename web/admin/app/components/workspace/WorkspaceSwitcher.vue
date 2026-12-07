<script setup lang="ts">
/** Sentinel value of the operator's "All clients (Center)" entry. */
const OPERATOR_CENTER = '__operator'

const { t } = useI18n()
const route = useRoute()
const roleLabel = useRoleLabel()
const session = useSessionStore()
const workspace = useWorkspaceStore()

const items = computed(() => {
  const workspaces = (session.me?.workspaces ?? []).map((workspace) => ({
    value: workspace.id,
    label: workspace.isSuspended
      ? t('switcher.optionSuspended', { name: workspace.name, role: roleLabel(workspace.role) })
      : t('switcher.option', { name: workspace.name, role: roleLabel(workspace.role) }),
  }))
  // The operator can open any client's workspace without being its member ("Wejdź jako klient").
  const current = workspace.current
  if (current && !workspaces.some((item) => item.value === current.workspaceId)) {
    workspaces.unshift({ value: current.workspaceId, label: current.workspaceName })
  }
  return session.isOperator
    ? [{ value: OPERATOR_CENTER, label: t('switcher.operatorCenter') }, ...workspaces]
    : workspaces
})

const selected = computed({
  get: () => {
    if (typeof route.params.workspaceId === 'string') {
      return route.params.workspaceId
    }
    if (session.isOperator && route.path.startsWith('/operator')) {
      return OPERATOR_CENTER
    }
    // Account pages keep the workspace the user came from.
    return workspace.current?.workspaceId
  },
  set: (id: string | undefined) => {
    if (id === OPERATOR_CENTER) {
      void navigateTo('/operator/workspaces')
    } else if (id) {
      void navigateTo(`/w/${id}`)
    }
  },
})
</script>

<template>
  <USelectMenu
    v-if="items.length > 0"
    v-model="selected"
    :items="items"
    value-key="value"
    :placeholder="t('switcher.choose')"
    :search-input="items.length > 7 ? { placeholder: t('switcher.search') } : false"
    :aria-label="t('shell.workspace')"
    class="w-full min-w-0 font-semibold sm:w-72"
    :ui="{ content: 'w-72 max-w-[calc(100vw-1.5rem)]' }"
  />
</template>
