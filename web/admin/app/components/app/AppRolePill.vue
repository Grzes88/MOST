<script setup lang="ts">
const { t } = useI18n()
const roleLabel = useRoleLabel()
const session = useSessionStore()
const workspace = useWorkspaceStore()

/** "You · Operator" for the operator, otherwise the role in the current workspace. */
const role = computed(() => {
  if (session.isOperator) {
    return t('shell.operatorRole')
  }
  return workspace.current ? roleLabel(workspace.current.role) : null
})
</script>

<template>
  <span
    v-if="role"
    class="inline-flex h-10 items-center rounded-full bg-pill px-3.5 text-sm font-semibold text-highlighted"
  >
    {{ t('shell.rolePill', { role }) }}
  </span>
</template>
