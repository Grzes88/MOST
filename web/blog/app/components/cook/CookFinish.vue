<script setup lang="ts">
// "Smacznego!" after the last step (mock-up 390 Gotowanie v2 koniec): cover photo, servings, back to the recipe,
// share, cook again.
import type { ImageView } from '~~/lib/blog/view'

defineProps<{ title: string; image: ImageView | null; servings: number; stepCount: number }>()
const emit = defineEmits<{ close: []; share: []; restart: [] }>()
const { t } = useI18n()
</script>

<template>
  <div class="flex flex-1 flex-col">
    <div class="relative">
      <RecipeImage
        :image="image"
        sizes="(min-width: 640px) 32rem, 100vw"
        class="aspect-[4/3] w-full bg-cook-photo"
      />
      <div
        class="absolute inset-x-0 bottom-0 h-1/2 bg-linear-to-t from-cook to-transparent"
        aria-hidden="true"
      />
    </div>
    <div
      class="relative -mt-8 flex flex-1 flex-col gap-3 px-5 pb-[calc(1.25rem+env(safe-area-inset-bottom))]"
    >
      <p
        class="self-start rounded-full bg-brand/60 px-3 py-1 text-sm font-semibold text-cook-action"
      >
        {{ t('cook.finish.done', stepCount) }}
      </p>
      <h2 class="font-display text-5xl font-bold">{{ t('cook.finish.title') }}</h2>
      <p class="text-lg text-cook-muted">
        {{ t('cook.finish.summary', { title, servings: t('recipe.servings', servings) }) }}
      </p>
      <div class="mt-auto flex flex-col gap-3 pt-8">
        <button
          type="button"
          class="min-h-14 cursor-pointer rounded-xl bg-cook-action text-lg font-bold text-cook-action-text hover:brightness-95"
          @click="emit('close')"
        >
          {{ t('cook.finish.backToRecipe') }}
        </button>
        <button
          type="button"
          class="flex min-h-14 cursor-pointer items-center justify-center gap-2 rounded-xl bg-cook-surface text-lg font-semibold hover:bg-cook-raised"
          @click="emit('share')"
        >
          <BlogIcon name="share-2" class="size-5" />
          {{ t('cook.finish.share') }}
        </button>
        <button
          type="button"
          class="min-h-11 cursor-pointer text-cook-muted underline-offset-4 hover:underline"
          @click="emit('restart')"
        >
          {{ t('cook.finish.restart') }}
        </button>
      </div>
    </div>
  </div>
</template>
