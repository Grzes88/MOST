<script setup lang="ts">
defineProps<{ title: string; description?: string }>()
</script>

<template>
  <!-- Phone: title above the actions, the actions take the full width; from sm side by side as before. -->
  <header class="flex flex-col gap-3 sm:flex-row sm:flex-wrap sm:items-end">
    <div class="min-w-0 sm:me-auto">
      <h1
        class="font-display text-[26px] leading-tight font-bold break-words text-highlighted sm:text-[32px]"
      >
        {{ title }}
      </h1>
      <p v-if="description" class="text-sm text-muted">{{ description }}</p>
    </div>
    <div
      v-if="$slots.actions"
      class="flex flex-col gap-2 *:w-full max-sm:*:justify-center sm:flex-row sm:items-center sm:*:w-auto"
    >
      <slot name="actions" />
    </div>
  </header>
</template>
