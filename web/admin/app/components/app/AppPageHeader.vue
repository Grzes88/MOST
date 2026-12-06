<script setup lang="ts">
defineProps<{ title: string; description?: string }>()
</script>

<template>
  <header class="flex flex-wrap items-end gap-3">
    <div class="me-auto min-w-0">
      <h1 class="font-display text-[32px] leading-tight font-bold text-highlighted">{{ title }}</h1>
      <p v-if="description" class="text-sm text-muted">{{ description }}</p>
    </div>
    <slot name="actions" />
  </header>
</template>
