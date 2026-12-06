<script setup lang="ts">
// 409 content.concurrency_conflict: someone saved the recipe meanwhile. Reloading drops what was typed here,
// so the user can first copy it (the form as JSON) to put it back by hand.
const open = defineModel<boolean>('open', { required: true })
const props = defineProps<{ draft: string }>()
const emit = defineEmits<{ reload: [] }>()

const { t } = useI18n()
const copied = ref(false)

async function copy(): Promise<void> {
  try {
    await navigator.clipboard.writeText(props.draft)
    copied.value = true
  } catch {
    copied.value = false
  }
}

watch(open, (value) => {
  if (value) copied.value = false
})
</script>

<template>
  <UModal
    v-model:open="open"
    :title="t('recipes.conflict.title')"
    :description="t('recipes.conflict.description')"
    :dismissible="false"
  >
    <template #body>
      <div class="flex flex-col gap-3">
        <p class="text-sm text-muted">{{ t('recipes.conflict.copyHint') }}</p>
        <UTextarea
          :model-value="draft"
          readonly
          :rows="6"
          class="w-full font-mono text-xs"
          :aria-label="t('recipes.conflict.yourChanges')"
        />
        <p v-if="copied" class="text-sm text-success" role="status">
          {{ t('recipes.conflict.copied') }}
        </p>
      </div>
    </template>
    <template #footer>
      <div class="flex w-full flex-wrap justify-end gap-2">
        <UButton
          color="neutral"
          variant="outline"
          :label="t('recipes.conflict.keepEditing')"
          @click="open = false"
        />
        <UButton
          color="neutral"
          variant="outline"
          icon="i-lucide-copy"
          :label="t('recipes.conflict.copy')"
          @click="copy"
        />
        <UButton
          icon="i-lucide-refresh-cw"
          :label="t('recipes.conflict.reload')"
          @click="emit('reload')"
        />
      </div>
    </template>
  </UModal>
</template>
