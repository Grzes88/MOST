<script setup lang="ts">
// Workspace routes: the middleware opens the workspace from the route (permissions from the API) before rendering.
const workspace = useWorkspaceStore()
</script>

<template>
  <NuxtPage v-if="workspace.current" />
</template>
