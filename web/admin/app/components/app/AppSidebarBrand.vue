<script setup lang="ts">
/**
 * Top of the sidebar (workspace panel, Operator Center, also in the phone drawer): a 36 × 36 square with the first
 * letter, always in the same place, and next to it the name (one line, truncated) with an optional subtitle.
 * Collapsed: the letter only; the full name stays in title and aria-label.
 */
const props = defineProps<{
  name: string
  to: string
  subtitle?: string
  /** Instead of the first letter of the name (Operator Center: "M"). */
  letter?: string
  collapsed?: boolean
}>()

const initial = computed(() => (props.letter ?? props.name.trim().charAt(0)).toLocaleUpperCase())
</script>

<template>
  <NuxtLink
    :to="to"
    :title="collapsed ? name : undefined"
    :aria-label="name"
    data-testid="sidebar-brand"
    class="flex min-w-0 items-center gap-3 rounded-md text-white focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-operator-accent"
  >
    <!-- Accent of the dark sidebars: the square and its dark letter keep ≥ 4.5:1 (test/unit/theme.test.ts). -->
    <span
      aria-hidden="true"
      data-testid="sidebar-brand-letter"
      class="flex size-9 shrink-0 items-center justify-center rounded-md bg-operator-accent font-display text-lg leading-none font-bold text-sidebar"
    >
      {{ initial }}
    </span>
    <span v-if="!collapsed" data-testid="sidebar-brand-text" class="flex min-w-0 flex-col">
      <!-- 20 + 16 px: both lines fit the 36 px of the square, so the row (and the square) never moves. -->
      <span class="truncate font-display text-[17px] leading-5 font-bold whitespace-nowrap">
        {{ name }}
      </span>
      <span
        v-if="subtitle"
        class="truncate text-xs leading-4 font-semibold tracking-[0.06em] whitespace-nowrap text-operator-accent"
      >
        {{ subtitle }}
      </span>
    </span>
  </NuxtLink>
</template>
