<script setup lang="ts">
// Grip for drag and drop plus up/down buttons for the keyboard and touch, for one row of a reorderable list.
defineProps<{
  index: number
  count: number
  /** Accessible names, e.g. "Przesuń składnik w górę". */
  upLabel: string
  downLabel: string
  gripLabel: string
  disabled?: boolean
  /** Bindings of useDragReorder().handle(index). */
  grip: Record<string, unknown>
}>()

const emit = defineEmits<{ move: [from: number, to: number] }>()
</script>

<template>
  <!-- Below md: no grip (HTML5 drag and drop does not work on touch) and 44 × 44 px arrows side by side. -->
  <div class="flex shrink-0 items-center">
    <span
      v-if="!disabled"
      v-bind="grip"
      class="hidden cursor-grab items-center rounded-sm p-1 text-dimmed hover:text-muted active:cursor-grabbing md:flex"
      :title="gripLabel"
    >
      <UIcon name="i-lucide-grip-vertical" class="size-4" />
    </span>
    <div class="flex md:flex-col">
      <UButton
        icon="i-lucide-chevron-up"
        color="neutral"
        variant="ghost"
        size="xs"
        class="max-md:size-11 max-md:justify-center"
        :aria-label="upLabel"
        :disabled="disabled || index === 0"
        @click="emit('move', index, index - 1)"
      />
      <UButton
        icon="i-lucide-chevron-down"
        color="neutral"
        variant="ghost"
        size="xs"
        class="max-md:size-11 max-md:justify-center"
        :aria-label="downLabel"
        :disabled="disabled || index === count - 1"
        @click="emit('move', index, index + 1)"
      />
    </div>
  </div>
</template>
