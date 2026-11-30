<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
import { storeToRefs } from 'pinia'
import { useI18n } from 'vue-i18n'
import { useWorkspaceStore } from '@/stores/workspace'

const { t } = useI18n()
const workspace = useWorkspaceStore()
const { current } = storeToRefs(workspace)
</script>

<template>
  <div v-if="current" class="workspace">
    <nav class="workspace__nav" :aria-label="t('nav.label')">
      <RouterLink :to="{ name: 'workspace', params: { workspaceId: current.workspaceId } }">
        {{ t('nav.overview') }}
      </RouterLink>
      <RouterLink
        v-if="workspace.can('Members', 'View')"
        :to="{ name: 'members', params: { workspaceId: current.workspaceId } }"
      >
        {{ t('nav.members') }}
      </RouterLink>
    </nav>
    <RouterView class="workspace__content" />
  </div>
</template>

<style scoped>
.workspace {
  display: grid;
  grid-template-columns: 12rem 1fr;
  min-block-size: calc(100vh - 3.5rem);
}

.workspace__nav {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
  padding-block: 1.5rem;
  padding-inline: 1rem;
  border-inline-end: 1px solid #ddd;
}

.workspace__nav .router-link-exact-active {
  font-weight: 600;
}

.workspace__content {
  padding-block: 1.5rem;
  padding-inline: 1.5rem;
}
</style>
