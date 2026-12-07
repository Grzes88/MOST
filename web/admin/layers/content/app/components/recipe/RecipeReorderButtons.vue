<script setup lang="ts">
// Grip for drag and drop plus up/down buttons for the keyboard, for one row of a reorderable list.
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
  <div class="flex shrink-0 items-center">
    <span
      v-if="!disabled"
      v-bind="grip"
      class="flex cursor-grab items-center rounded-sm p-1 text-dimmed hover:text-muted active:cursor-grabbing"
      :title="gripLabel"
    >
      <UIcon name="i-lucide-grip-vertical" class="size-4" />
    </span>
    <div class="flex flex-col">
      <UButton
        icon="i-lucide-chevron-up"
        color="neutral"
        variant="ghost"
        size="xs"
        :aria-label="upLabel"
        :disabled="disabled || index === 0"
        @click="emit('move', index, index - 1)"
      />
      <UButton
        icon="i-lucide-chevron-down"
        color="neutral"
        variant="ghost"
        size="xs"
        :aria-label="downLabel"
        :disabled="disabled || index === count - 1"
        @click="emit('move', index, index + 1)"
      />
    </div>
  </div>
</template>
