<script setup lang="ts">
import type { RecipeFormState } from '../../utils/recipeForm'

// Cover image: drop or pick a file, preview, alternative text, change and removal. The page uploads the file.
const state = defineModel<RecipeFormState>({ required: true })
const props = defineProps<{ uploading?: boolean; disabled?: boolean; canUpload: boolean }>()
const emit = defineEmits<{ upload: [file: File]; remove: [] }>()

const { t, n } = useI18n()
const input = useTemplateRef('input')
const dragOver = ref(false)
const problem = ref<string | null>(null)

/** The 800 px variant (or the largest smaller one) for the preview. */
const preview = computed(() => {
  const variants = state.value.cover?.variants ?? []
  return variants.find((v) => v.width >= 800) ?? variants.at(-1) ?? null
})
const locked = computed(() => props.disabled || props.uploading || !props.canUpload)

function take(file: File | undefined): void {
  if (!file || locked.value) {
    return
  }
  const issue = imageFileProblem(file)
  if (issue === 'type') {
    problem.value = t('recipes.cover.wrongType')
  } else if (issue === 'size') {
    problem.value = t('recipes.cover.tooLarge', {
      max: n(recipeLimits.imageMaxBytes / 1024 / 1024, 'integer'),
    })
  } else {
    problem.value = null
    emit('upload', file)
  }
}

function onDrop(event: DragEvent): void {
  dragOver.value = false
  take(event.dataTransfer?.files[0])
}

function onPick(event: Event): void {
  const target = event.target as HTMLInputElement
  take(target.files?.[0])
  target.value = ''
}

defineExpose({ setProblem: (message: string | null) => (problem.value = message) })
</script>

<template>
  <UCard :ui="{ header: 'text-[17px]' }">
    <template #header>{{ t('recipes.cover.title') }}</template>
    <div class="flex flex-col gap-3">
      <div
        class="relative flex aspect-video items-center justify-center overflow-hidden rounded-md bg-pill"
        :class="dragOver ? 'ring-2 ring-primary' : ''"
        @dragover.prevent="dragOver = !locked"
        @dragleave="dragOver = false"
        @drop.prevent="onDrop"
      >
        <img
          v-if="preview"
          :src="preview.url"
          :alt="state.coverAltText"
          class="size-full object-cover"
        />
        <div v-else class="flex flex-col items-center gap-1 text-sm text-muted">
          <UIcon name="i-lucide-image" class="size-7" />
          {{ t('recipes.cover.main') }}
        </div>
        <div
          v-if="uploading"
          class="absolute inset-0 flex items-center justify-center gap-2 bg-default/80 text-sm font-medium text-highlighted"
          role="status"
        >
          <UIcon name="i-lucide-loader-circle" class="size-5 animate-spin" />
          {{ t('recipes.cover.uploading') }}
        </div>
      </div>

      <template v-if="!disabled && canUpload">
        <input
          ref="input"
          type="file"
          accept="image/jpeg,image/png,image/webp"
          class="sr-only"
          :aria-label="t('recipes.cover.pick')"
          @change="onPick"
        />
        <UButton
          color="neutral"
          variant="outline"
          block
          :icon="uploading ? undefined : 'i-lucide-upload'"
          :loading="uploading"
          :disabled="uploading"
          class="border border-dashed border-accented ring-0"
          :label="
            uploading
              ? t('recipes.cover.uploading')
              : state.cover
                ? t('recipes.cover.change')
                : t('recipes.cover.drop')
          "
          @click="input?.click()"
        />
        <p class="text-xs text-muted">{{ t('recipes.cover.formats') }}</p>
      </template>
      <p v-if="problem" class="text-sm text-error" role="alert">{{ problem }}</p>
      <UFormField name="cover" />

      <template v-if="state.cover">
        <UFormField
          :label="t('recipes.cover.altText')"
          name="coverAltText"
          :hint="`${state.coverAltText.length}/${recipeLimits.altTextMax}`"
          :help="t('recipes.cover.altTextHelp')"
        >
          <UInput v-model="state.coverAltText" class="w-full" />
        </UFormField>
        <UButton
          v-if="!disabled"
          color="neutral"
          variant="ghost"
          icon="i-lucide-image-off"
          class="self-start"
          :disabled="uploading"
          :label="t('recipes.cover.remove')"
          @click="emit('remove')"
        />
      </template>
    </div>
  </UCard>
</template>
