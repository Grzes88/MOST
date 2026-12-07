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
          class="flex gap-3 rounded-md p-1"
          :class="drag.over.value === index ? 'bg-pill' : ''"
        >
          <div class="flex shrink-0 flex-col items-center gap-1">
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
              class="flex-col"
              @move="move"
            />
          </div>

          <div class="flex min-w-0 flex-1 flex-col gap-2">
            <div class="flex items-start gap-2">
              <UFormField :name="`steps.${index}.text`" class="flex-1">
                <UTextarea
                  v-model="step.text"
                  :rows="2"
                  autoresize
                  class="w-full"
                  :aria-label="t('recipes.steps.textOf', { n: index + 1 })"
                />
              </UFormField>
              <UFormField :name="`steps.${index}.timer`" class="w-[110px] shrink-0">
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
        class="self-start border border-dashed border-accented ring-0"
        :label="t('recipes.steps.add')"
        @click="add"
      />
    </div>
  </UCard>
</template>
