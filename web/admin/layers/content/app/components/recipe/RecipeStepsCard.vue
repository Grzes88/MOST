<script setup lang="ts">
import type { RecipeFormState } from '../../utils/recipeForm'

const state = defineModel<RecipeFormState>({ required: true })
defineProps<{ disabled?: boolean }>()

const { t } = useI18n()

function move(from: number, to: number): void {
  moveItem(state.value.steps, from, to)
}
const drag = useDragReorder(move)

function add(): void {
  state.value.steps.push(emptyStep())
}

function remove(index: number): void {
  state.value.steps.splice(index, 1)
}

/** Shows the timer as typed in the canonical form once the field is left (`20` → `20:00`). */
function normalizeTimer(index: number): void {
  const step = state.value.steps[index]
  const seconds = step ? parseTimer(step.timer) : undefined
  if (step && typeof seconds === 'number') {
    step.timer = formatTimer(seconds)
  }
}
</script>

<template>
  <UCard :ui="{ header: 'text-[17px]' }">
    <template #header>{{ t('recipes.steps.title') }}</template>

    <div class="flex flex-col gap-3">
      <ol v-if="state.steps.length > 0" class="flex flex-col gap-4">
        <li
          v-for="(step, index) in state.steps"
          :key="step.id"
          v-bind="disabled ? {} : drag.target(index)"
          data-testid="step-row"
          class="flex flex-col gap-2 rounded-md p-1 sm:flex-row sm:gap-3"
          :class="drag.over.value === index ? 'bg-pill' : ''"
        >
          <!-- Phone: number, arrows and remove in one row above the text; from sm a column at the side. -->
          <div class="flex shrink-0 items-center gap-1 sm:flex-col">
            <span
              class="flex size-8 items-center justify-center rounded-full bg-primary/10 text-sm font-semibold text-primary"
              aria-hidden="true"
            >
              {{ index + 1 }}
            </span>
            <RecipeReorderButtons
              v-if="!disabled"
              :index="index"
              :count="state.steps.length"
              :grip="drag.handle(index)"
              :up-label="t('recipes.steps.moveUp', { n: index + 1 })"
              :down-label="t('recipes.steps.moveDown', { n: index + 1 })"
              :grip-label="t('recipes.reorder.grip')"
              class="sm:flex-col"
              @move="move"
            />
            <UButton
              v-if="!disabled"
              icon="i-lucide-trash-2"
              color="neutral"
              variant="ghost"
              class="ms-auto size-11 justify-center sm:hidden"
              :aria-label="t('recipes.steps.remove', { n: index + 1 })"
              @click="remove(index)"
            />
          </div>

          <div class="flex min-w-0 flex-1 flex-col gap-2">
            <div class="flex flex-col gap-2 sm:flex-row sm:items-start">
              <UFormField :name="`steps.${index}.text`" class="min-w-0 sm:flex-1">
                <UTextarea
                  v-model="step.text"
                  :rows="2"
                  autoresize
                  class="w-full"
                  :aria-label="t('recipes.steps.textOf', { n: index + 1 })"
                />
              </UFormField>
              <UFormField :name="`steps.${index}.timer`" class="w-full shrink-0 sm:w-[110px]">
                <UInput
                  v-model="step.timer"
                  icon="i-lucide-timer"
                  :placeholder="t('recipes.steps.timerPlaceholder')"
                  :aria-label="t('recipes.steps.timerOf', { n: index + 1 })"
                  class="w-full"
                  @blur="normalizeTimer(index)"
                />
              </UFormField>
              <UButton
                v-if="!disabled"
                icon="i-lucide-trash-2"
                color="neutral"
                variant="ghost"
                class="hidden sm:inline-flex"
                :aria-label="t('recipes.steps.remove', { n: index + 1 })"
                @click="remove(index)"
              />
            </div>

            <p
              v-if="step.text.length > recipeLimits.longStep"
              class="flex items-center gap-1.5 text-sm text-warning"
            >
              <UIcon name="i-lucide-lightbulb" class="size-4 shrink-0" />
              {{ t('recipes.steps.longHint') }}
            </p>

            <div class="grid gap-3 sm:grid-cols-[minmax(0,220px)_1fr]">
              <UFormField
                v-if="step.timer.trim() !== '' || step.timerLabel !== ''"
                :label="t('recipes.steps.timerLabel')"
                :name="`steps.${index}.timerLabel`"
                :ui="{ label: 'text-xs font-medium text-muted' }"
              >
                <UInput
                  v-model="step.timerLabel"
                  size="md"
                  :placeholder="t('recipes.steps.timerLabelPlaceholder', { n: index + 1 })"
                  class="w-full"
                />
              </UFormField>
              <UFormField :name="`steps.${index}.ingredientKeys`" class="sm:col-start-2">
                <RecipeStepIngredients
                  v-model="step.ingredientKeys"
                  :ingredients="state.ingredients"
                  :step-number="index + 1"
                  :disabled="disabled"
                />
              </UFormField>
            </div>
          </div>
        </li>
      </ol>
      <p v-else class="text-sm text-muted">{{ t('recipes.steps.empty') }}</p>

      <UFormField name="steps" />

      <UButton
        v-if="!disabled"
        icon="i-lucide-plus"
        color="neutral"
        variant="outline"
        class="self-start border border-dashed border-accented ring-0 max-sm:w-full max-sm:justify-center"
        :label="t('recipes.steps.add')"
        @click="add"
      />
    </div>
  </UCard>
</template>
