<script setup lang="ts">
// "Tak ma wyglądać": a photo of the step, a thumbnail that opens full screen (mock-up 390 Gotowanie v2 zdjęcie).
// Closed with ✕, "Wróć do kroku", Escape or a swipe down. The API has no step photos yet (separate issue): the
// parent passes null and nothing is shown.
import type { StepPhoto } from '~/utils/recipeState'

defineProps<{ photo: StepPhoto | null; stepLabel: string }>()
const { t } = useI18n()
const open = ref(false)
const sheet = useTemplateRef('sheet')
const closeButton = useTemplateRef('closeButton')
const thumbnail = useTemplateRef('thumbnail')

const SWIPE_CLOSE_PX = 90
let startY: number | null = null

function show(): void {
  open.value = true
  void nextTick(() => closeButton.value?.focus())
}

function close(): void {
  open.value = false
  void nextTick(() => thumbnail.value?.focus())
}

function onPointerDown(event: PointerEvent): void {
  startY = event.clientY
}

function onPointerMove(event: PointerEvent): void {
  if (startY === null || !sheet.value) return
  const offset = Math.max(0, event.clientY - startY)
  // CSSOM, not a style attribute: allowed by the CSP (style-src 'self').
  sheet.value.style.transform = `translateY(${offset}px)`
}

function onPointerUp(event: PointerEvent): void {
  if (startY === null) return
  const offset = event.clientY - startY
  startY = null
  if (sheet.value) sheet.value.style.transform = ''
  if (offset > SWIPE_CLOSE_PX) close()
}

defineExpose({ isOpen: open, close })
</script>

<template>
  <template v-if="photo">
    <button
      ref="thumbnail"
      type="button"
      class="flex w-full cursor-pointer items-center gap-3 rounded-xl border border-cook-line bg-cook-surface p-2 text-start hover:bg-cook-raised"
      @click="show"
    >
      <img
        :src="photo.src"
        :alt="photo.alt"
        class="size-18 shrink-0 rounded-lg bg-cook-photo object-cover"
      />
      <span class="min-w-0 flex-1">
        <span class="block font-semibold">{{ t('cook.photo.title') }}</span>
        <span class="block text-sm text-cook-muted">{{ t('cook.photo.hint') }}</span>
      </span>
      <BlogIcon name="zoom-in" class="me-2 size-6 text-cook-muted" />
    </button>

    <div
      v-if="open"
      ref="sheet"
      role="dialog"
      aria-modal="true"
      :aria-label="t('cook.photo.title')"
      class="fixed inset-0 z-10 flex touch-none flex-col bg-cook px-5 pt-3 pb-[calc(1rem+env(safe-area-inset-bottom))] transition-transform"
      @pointerdown="onPointerDown"
      @pointermove="onPointerMove"
      @pointerup="onPointerUp"
      @pointercancel="onPointerUp"
      @keydown.esc.stop="close"
    >
      <div class="mx-auto mb-3 h-1.5 w-12 rounded-full bg-cook-line" aria-hidden="true" />
      <div class="flex items-start justify-between gap-4">
        <div>
          <p class="text-sm text-cook-muted">{{ stepLabel }}</p>
          <h2 class="text-2xl font-bold">{{ t('cook.photo.title') }}</h2>
        </div>
        <button
          ref="closeButton"
          type="button"
          class="grid size-12 cursor-pointer place-items-center rounded-xl bg-cook-surface hover:bg-cook-raised"
          :aria-label="t('cook.photo.close')"
          @click="close"
        >
          <BlogIcon name="x" class="size-5" />
        </button>
      </div>
      <img
        :src="photo.src"
        :alt="photo.alt"
        class="mt-4 min-h-0 w-full flex-1 rounded-2xl bg-cook-photo object-cover"
      />
      <p v-if="photo.caption" class="mt-4 text-lg">{{ photo.caption }}</p>
      <button
        type="button"
        class="mt-6 min-h-14 cursor-pointer rounded-xl bg-cook-surface text-lg font-semibold hover:bg-cook-raised"
        @click="close"
      >
        {{ t('cook.photo.back') }}
      </button>
      <p class="mt-2 text-center text-sm text-cook-muted">{{ t('cook.photo.swipe') }}</p>
    </div>
  </template>
</template>
