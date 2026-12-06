<script setup lang="ts">
defineProps<{ title: string; description?: string; icon?: string; to: string }>()
</script>

<template>
  <UPageCard
    :title="title"
    :description="description"
    :icon="icon"
    :to="to"
    variant="outline"
    :ui="{ root: 'rounded-lg bg-default', title: 'text-[17px]', leadingIcon: 'text-primary' }"
  />
</template>
