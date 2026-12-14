<script setup lang="ts">
// "Tryb gotowania", "Udostępnij" (Web Share API, otherwise the link is copied), "Drukuj" (print CSS: ingredients
// and steps only).
const props = defineProps<{ title: string; url: string | null }>()
const emit = defineEmits<{ cook: [] }>()
const { t } = useI18n()
const status = ref('')

async function share(): Promise<void> {
  const result = await shareLink(props.title, props.url ?? window.location.href)
  status.value =
    result === 'copied'
      ? t('recipe.linkCopied')
      : result === 'failed'
        ? t('recipe.shareFailed')
        : ''
}

const secondary =
  'flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-lg border border-line-strong px-4 font-medium hover:bg-soft'
</script>

<template>
  <div class="print-hide flex flex-col gap-2 lg:flex-row lg:items-center">
    <button
      type="button"
      class="flex min-h-12 cursor-pointer items-center justify-center gap-2 rounded-lg bg-brand px-5 font-semibold text-white hover:bg-brand-hover"
      @click="emit('cook')"
    >
      <BlogIcon name="play" class="size-4" />
      {{ t('recipe.cookMode') }}
    </button>
    <div class="grid grid-cols-2 gap-2 lg:flex">
      <button type="button" :class="secondary" @click="share">
        <BlogIcon name="share-2" class="size-4" />
        {{ t('recipe.share') }}
      </button>
      <button type="button" :class="secondary" @click="printPage">
        <BlogIcon name="printer" class="size-4" />
        {{ t('recipe.print') }}
      </button>
    </div>
    <p role="status" class="min-h-5 text-sm text-muted lg:min-h-0">{{ status }}</p>
  </div>
</template>
