<script setup lang="ts">
// Running timers of the cooking mode (several at once): progress ring, time left, end time; amber like the mock-up.
import { elapsedShare, formatDuration, remainingMs, type RecipeTimer } from '~/utils/recipeState'

defineProps<{ timers: RecipeTimer[]; now: number }>()
const emit = defineEmits<{ stop: [index: number] }>()
const { t, d } = useI18n()

const RADIUS = 18
const CIRCUMFERENCE = 2 * Math.PI * RADIUS
</script>

<template>
  <ul v-if="timers.length" class="flex flex-col gap-2">
    <li
      v-for="(timer, index) in timers"
      :key="timer.endsAt"
      class="flex items-center gap-3 rounded-xl bg-cook-surface px-3 py-2"
      :class="remainingMs(timer, now) === 0 && 'ring-2 ring-cook-timer'"
    >
      <svg viewBox="0 0 44 44" class="size-11 shrink-0 -rotate-90" aria-hidden="true">
        <circle cx="22" cy="22" :r="RADIUS" fill="none" stroke-width="5" class="stroke-cook-line" />
        <circle
          cx="22"
          cy="22"
          :r="RADIUS"
          fill="none"
          stroke-width="5"
          stroke-linecap="round"
          class="stroke-cook-timer"
          :stroke-dasharray="CIRCUMFERENCE"
          :stroke-dashoffset="CIRCUMFERENCE * (1 - elapsedShare(timer, now))"
        />
      </svg>
      <div class="min-w-0 flex-1">
        <p class="truncate text-sm text-cook-muted">
          {{ t('cook.timerOf', { label: timer.label, time: d(new Date(timer.endsAt), 'clock') }) }}
        </p>
        <p class="font-display text-xl font-bold text-cook-timer tabular-nums" role="timer">
          <template v-if="remainingMs(timer, now) > 0">
            {{ formatDuration(remainingMs(timer, now)) }}
            <span class="text-sm font-normal text-cook-muted">{{ t('cook.timerLeft') }}</span>
          </template>
          <template v-else>{{ t('cook.timerDone') }}</template>
        </p>
      </div>
      <button
        type="button"
        class="grid size-11 shrink-0 cursor-pointer place-items-center rounded-lg text-cook-muted hover:bg-cook-raised"
        :aria-label="t('cook.stopTimer', { label: timer.label })"
        @click="emit('stop', index)"
      >
        <BlogIcon name="x" class="size-5" />
      </button>
    </li>
  </ul>
</template>
