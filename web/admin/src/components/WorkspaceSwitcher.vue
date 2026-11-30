<script setup lang="ts">
import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { useRoleLabel } from '@/composables/useRoleLabel'
import { useSessionStore } from '@/stores/session'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const roleLabel = useRoleLabel()
const { me } = storeToRefs(useSessionStore())

const selected = computed(() => (route.params.workspaceId as string | undefined) ?? '')

function open(event: Event): void {
  const id = (event.target as HTMLSelectElement).value
  if (id) {
    void router.push({ name: 'workspace', params: { workspaceId: id } })
  }
}
</script>

<template>
  <label v-if="me && me.workspaces.length > 0" class="workspace-switcher">
    <span>{{ t('workspace.switcher') }}</span>
    <select :value="selected" @change="open">
      <option value="" disabled>{{ t('workspace.choose') }}</option>
      <option v-for="workspace in me.workspaces" :key="workspace.id" :value="workspace.id">
        {{
          workspace.isSuspended
            ? t('workspace.optionSuspended', {
                name: workspace.name,
                role: roleLabel(workspace.role),
              })
            : t('workspace.option', { name: workspace.name, role: roleLabel(workspace.role) })
        }}
      </option>
    </select>
  </label>
</template>

<style scoped>
.workspace-switcher {
  display: inline-flex;
  align-items: center;
  gap: 0.5rem;
}
</style>
