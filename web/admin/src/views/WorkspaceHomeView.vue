<script setup lang="ts">
import { computed } from 'vue'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { useRoleLabel } from '@/composables/useRoleLabel'
import { useSessionStore } from '@/stores/session'
import { useWorkspaceStore } from '@/stores/workspace'

const { t } = useI18n()
const roleLabel = useRoleLabel()
const { current } = storeToRefs(useWorkspaceStore())
const { me, isOperator } = storeToRefs(useSessionStore())

const suspended = computed(
  () => me.value?.workspaces.find((w) => w.id === current.value?.workspaceId)?.isSuspended ?? false,
)
</script>

<template>
  <main v-if="current">
    <h1>{{ current.workspaceName }}</h1>
    <p>
      {{
        isOperator
          ? t('workspace.operatorView')
          : t('workspace.yourRole', { role: roleLabel(current.role) })
      }}
    </p>
    <p v-if="suspended" class="notice">{{ t('workspace.suspended') }}</p>
  </main>
</template>

<style scoped>
.notice {
  padding-block: 0.5rem;
  padding-inline: 0.75rem;
  border-inline-start: 4px solid #b00020;
  background: #fbeaea;
}
</style>
