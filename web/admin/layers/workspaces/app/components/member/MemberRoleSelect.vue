<script setup lang="ts">
import type { WorkspaceRole } from '~/utils/api/types'

defineProps<{ roles: readonly WorkspaceRole[]; disabled?: boolean; label?: string }>()
const role = defineModel<WorkspaceRole>({ required: true })

const roleLabel = useRoleLabel()
</script>

<template>
  <USelect
    v-model="role"
    :items="roles.map((value) => ({ value, label: roleLabel(value) }))"
    :disabled="disabled"
    :aria-label="label"
    class="w-40"
  />
</template>
