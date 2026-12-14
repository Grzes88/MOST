<script setup lang="ts">
// The steps (<ol>), numbered, each with an anchor (#krok-N, also in the JSON-LD) and the timer badge.
import type { StepView } from '~~/lib/blog/view'

defineProps<{ steps: StepView[] }>()
const { t } = useI18n()
</script>

<template>
  <section aria-labelledby="steps-title">
    <h2 id="steps-title" class="text-2xl font-bold">{{ t('recipe.steps') }}</h2>
    <ol class="mt-4 flex flex-col gap-5">
      <li v-for="(step, index) in steps" :id="`krok-${index + 1}`" :key="index" class="flex gap-3">
        <span
          class="grid size-8 shrink-0 place-items-center rounded-full bg-soft text-sm font-bold text-brand"
          aria-hidden="true"
        >
          {{ index + 1 }}
        </span>
        <div class="flex min-w-0 flex-col items-start gap-2 pt-1">
          <span class="sr-only">{{ t('recipe.step', { number: index + 1 }) }}</span>
          <p class="leading-relaxed">{{ step.text }}</p>
          <p
            v-if="step.timerSeconds"
            class="print-hide inline-flex items-center gap-1 rounded-full bg-brand-soft px-2.5 py-1 text-xs font-semibold text-brand"
          >
            <BlogIcon name="timer" class="size-3.5" />
            {{
              t('recipe.timer', {
                minutes: t('recipe.minutes', { count: Math.ceil(step.timerSeconds / 60) }),
              })
            }}
          </p>
        </div>
      </li>
    </ol>
  </section>
</template>
