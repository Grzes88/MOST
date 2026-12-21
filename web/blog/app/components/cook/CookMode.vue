<script setup lang="ts">
// The cooking mode v2 (mock-ups 390 Gotowanie v2, v2 zdjęcie, v2 koniec): full screen, warm dark background, brand
// green only on actions, amber timers. On a desktop the same layout, centered and narrow. Opened from the recipe
// page (#gotowanie); servings, step and timers are the page's state, saved per recipe (useRecipeState).
import { formatAmount } from '../../../../shared/recipe/ingredient'
import { scaleQuantity } from '~~/lib/blog/quantity'
import type { IngredientView, RecipeView } from '~~/lib/blog/view'
import { formatDuration, startTimer, type RecipeTimer, type StepPhoto } from '~/utils/recipeState'

const props = defineProps<{ recipe: RecipeView; url: string | null }>()
const servings = defineModel<number>('servings', { required: true })
const step = defineModel<number>('step', { required: true })
const timers = defineModel<RecipeTimer[]>('timers', { required: true })
const emit = defineEmits<{ close: [] }>()

const { t } = useI18n()
const finished = ref(false)
const root = useTemplateRef('root')
const photoView = useTemplateRef('photoView')
const wake = useWakeLock()
const { now, unlockSound } = useTimerClock(timers)

const count = computed(() => props.recipe.steps.length)
const current = computed(() => props.recipe.steps[step.value] ?? props.recipe.steps[0])
const isLast = computed(() => step.value >= count.value - 1)
const nextStep = computed(() => props.recipe.steps[step.value + 1] ?? null)

const ingredients = computed(() => {
  const byKey = new Map<string, IngredientView>()
  for (const group of props.recipe.ingredientGroups) {
    for (const item of group.items) byKey.set(item.key, item)
  }
  return byKey
})

const needed = computed(() =>
  (current.value?.ingredientKeys ?? []).flatMap((key) => {
    const item = ingredients.value.get(key)
    if (!item) return []
    const amount = formatAmount(
      scaleQuantity(item.quantity, props.recipe.servings, servings.value),
      item.unit,
    )
    return [{ key, amount, name: item.name }]
  }),
)

const stepLabel = computed(() => t('cook.stepOf', { current: step.value + 1, count: count.value }))
const timerLabel = computed(
  () => current.value?.timerLabel || t('cook.timerStep', { number: step.value + 1 }),
)
const timerRunning = computed(() =>
  timers.value.some((timer) => timer.step === step.value && timer.endsAt > now.value),
)
// No step photos in the API yet (separate issue): the component is ready, the data is not.
const photo = computed<StepPhoto | null>(() => null)

function go(index: number): void {
  finished.value = false
  step.value = Math.min(Math.max(0, index), count.value - 1)
}

function next(): void {
  if (isLast.value) finished.value = true
  else go(step.value + 1)
}

function back(): void {
  if (finished.value) finished.value = false
  else go(step.value - 1)
}

function runTimer(): void {
  const seconds = current.value?.timerSeconds
  if (!seconds) return
  unlockSound()
  timers.value = [...timers.value, startTimer(step.value, timerLabel.value, seconds, Date.now())]
}

function stopTimer(index: number): void {
  timers.value = timers.value.filter((_, position) => position !== index)
}

function restart(): void {
  finished.value = false
  step.value = 0
}

async function share(): Promise<void> {
  await shareLink(props.recipe.title, props.url ?? window.location.href.split('#')[0]!)
}

function onKey(event: KeyboardEvent): void {
  if (photoView.value?.isOpen) return
  if (event.key === 'ArrowRight') next()
  else if (event.key === 'ArrowLeft') back()
  else if (event.key === 'Escape') emit('close')
  else return
  event.preventDefault()
}

onMounted(() => {
  document.documentElement.classList.add('overflow-hidden')
  root.value?.focus()
})
onBeforeUnmount(() => {
  document.documentElement.classList.remove('overflow-hidden')
})

const wakeIcon = computed(() =>
  wake.state.value === 'on' ? 'sun' : wake.state.value === 'off' ? 'sun-dim' : 'monitor-off',
)
const wakeLabel = computed(() =>
  wake.state.value === 'on'
    ? t('cook.wakeOn')
    : wake.state.value === 'off'
      ? t('cook.wakeOff')
      : t('cook.wakeUnsupported'),
)
</script>

<template>
  <div
    ref="root"
    role="dialog"
    aria-modal="true"
    :aria-label="t('cook.label', { title: recipe.title })"
    tabindex="-1"
    class="fixed inset-0 z-50 overflow-y-auto bg-cook text-cook-text outline-none"
    @keydown="onKey"
  >
    <div class="mx-auto flex min-h-full max-w-lg flex-col sm:border-x sm:border-cook-line">
      <CookFinish
        v-if="finished"
        :title="recipe.title"
        :image="recipe.image"
        :servings="servings"
        :step-count="count"
        @close="emit('close')"
        @share="share"
        @restart="restart"
      />

      <div
        v-else
        class="relative flex flex-1 flex-col gap-4 px-5 pt-4 pb-[calc(1rem+env(safe-area-inset-bottom))]"
      >
        <div class="flex items-center gap-2">
          <button
            type="button"
            class="grid size-12 shrink-0 cursor-pointer place-items-center rounded-xl bg-cook-surface hover:bg-cook-raised"
            :aria-label="t('cook.close')"
            @click="emit('close')"
          >
            <BlogIcon name="x" class="size-5" />
          </button>
          <RecipeServings
            v-model="servings"
            :base="recipe.servings"
            dark
            class="min-h-12 flex-1 justify-between rounded-xl bg-cook-surface px-1"
          />
          <button
            type="button"
            class="grid size-12 shrink-0 cursor-pointer place-items-center rounded-xl bg-cook-surface hover:bg-cook-raised"
            :class="wake.state.value === 'on' ? 'text-cook-action' : 'text-cook-muted'"
            :aria-label="wakeLabel"
            :title="wakeLabel"
            :aria-pressed="wake.state.value === 'on'"
            :disabled="wake.state.value === 'unsupported'"
            @click="wake.state.value === 'on' ? wake.release() : wake.request()"
          >
            <BlogIcon :name="wakeIcon" class="size-5" />
          </button>
        </div>

        <CookTimers :timers="timers" :now="now" @stop="stopTimer" />

        <div class="flex flex-col gap-2">
          <p class="text-sm font-semibold text-cook-muted">
            {{ stepLabel }}
          </p>
          <ol class="flex gap-1.5">
            <li v-for="(_, index) in recipe.steps" :key="index" class="flex-1">
              <button
                type="button"
                class="block h-6 w-full cursor-pointer py-2.5"
                :aria-label="t('cook.goToStep', { number: index + 1 })"
                :aria-current="index === step ? 'step' : undefined"
                @click="go(index)"
              >
                <span
                  class="block h-1 rounded-full"
                  :class="
                    index === step
                      ? 'bg-cook-action'
                      : index < step
                        ? 'bg-cook-action/50'
                        : 'bg-cook-line'
                  "
                />
              </button>
            </li>
          </ol>
        </div>

        <div class="relative">
          <span
            class="pointer-events-none absolute -top-6 end-0 font-display text-[10rem] leading-none font-bold text-cook-text/5 select-none"
            aria-hidden="true"
          >
            {{ step + 1 }}
          </span>
          <p
            class="relative font-display text-[1.75rem] leading-tight font-medium sm:text-3xl"
            aria-live="polite"
          >
            {{ current?.text }}
          </p>
        </div>

        <section v-if="needed.length" class="flex flex-col gap-2" aria-labelledby="needed-title">
          <h2
            id="needed-title"
            class="text-xs font-semibold tracking-wider text-cook-muted uppercase"
          >
            {{ t('cook.needed') }}
          </h2>
          <ul class="flex flex-wrap gap-2">
            <li
              v-for="item in needed"
              :key="item.key"
              class="rounded-full bg-cook-surface px-4 py-2"
            >
              <strong>{{ item.amount }}</strong> {{ item.name }}
            </li>
          </ul>
        </section>

        <CookStepPhoto ref="photoView" :photo="photo" :step-label="stepLabel" />

        <button
          v-if="current?.timerSeconds && !timerRunning"
          type="button"
          class="min-h-14 cursor-pointer rounded-xl border-2 border-cook-action text-lg font-semibold text-cook-action hover:bg-cook-action/10"
          @click="runTimer"
        >
          {{ t('cook.startTimer', { time: formatDuration(current.timerSeconds * 1000) }) }}
        </button>

        <div class="mt-auto grid grid-cols-[auto_1fr] gap-3 pt-6">
          <button
            type="button"
            class="min-h-16 cursor-pointer rounded-xl bg-cook-surface px-6 text-lg font-semibold hover:bg-cook-raised disabled:cursor-default disabled:opacity-40"
            :disabled="step === 0"
            @click="back"
          >
            {{ t('cook.back') }}
          </button>
          <button
            type="button"
            class="flex min-h-16 min-w-0 cursor-pointer flex-col items-center justify-center rounded-xl bg-cook-action px-4 text-cook-action-text hover:brightness-95"
            @click="next"
          >
            <span class="text-lg font-bold">{{ t('cook.next') }}</span>
            <span class="w-full truncate text-center text-sm">
              {{
                nextStep
                  ? t('cook.nextStep', { number: step + 2, text: nextStep.text })
                  : t('cook.finishPreview')
              }}
            </span>
          </button>
        </div>
      </div>
    </div>
  </div>
</template>
