<script setup lang="ts">
// Tags as pills "name ×" with a dashed "+ tag" button (mock-up AdminRecipeEdit). Lowercased as the API expects.
const tags = defineModel<string[]>({ required: true })
defineProps<{ disabled?: boolean }>()

const { t } = useI18n()
const adding = ref(false)
const draft = ref('')
const problem = ref<string | null>(null)

function add(): void {
  const tag = draft.value.trim().toLowerCase()
  if (tag === '') {
    adding.value = false
    return
  }
  if (!isValidTag(tag)) {
    problem.value = t('recipes.validation.tagInvalid', {
      min: recipeLimits.tagMin,
      max: recipeLimits.tagMax,
    })
    return
  }
  if (tags.value.includes(tag)) {
    problem.value = t('recipes.validation.tagDuplicate')
    return
  }
  if (tags.value.length >= recipeLimits.tagsMax) {
    problem.value = t('recipes.validation.tagsTooMany', { max: recipeLimits.tagsMax })
    return
  }
  tags.value = [...tags.value, tag]
  draft.value = ''
  problem.value = null
}

function remove(tag: string): void {
  tags.value = tags.value.filter((x) => x !== tag)
}

function cancel(): void {
  adding.value = false
  draft.value = ''
  problem.value = null
}
</script>

<template>
  <div class="flex flex-col gap-1">
    <div class="flex flex-wrap items-center gap-2">
      <span
        v-for="tag in tags"
        :key="tag"
        class="inline-flex items-center gap-1 rounded-full bg-pill py-1 ps-3 pe-1.5 text-[13px] text-highlighted"
      >
        {{ tag }}
        <UButton
          v-if="!disabled"
          icon="i-lucide-x"
          color="neutral"
          variant="ghost"
          size="xs"
          class="relative rounded-full p-0.5 max-md:after:absolute max-md:after:-inset-3 max-md:after:content-['']"
          :aria-label="t('recipes.tags.remove', { tag })"
          @click="remove(tag)"
        />
      </span>
      <template v-if="!disabled">
        <UInput
          v-if="adding"
          v-model="draft"
          size="sm"
          class="w-40 max-md:[&_input]:min-h-11"
          autofocus
          :aria-label="t('recipes.tags.new')"
          :placeholder="t('recipes.tags.placeholder')"
          @keydown.enter.prevent="add"
          @keydown.escape.prevent="cancel"
          @blur="add"
        />
        <UButton
          v-else
          icon="i-lucide-plus"
          color="neutral"
          variant="outline"
          size="sm"
          class="rounded-full border border-dashed border-accented ring-0 max-md:min-h-11"
          :label="t('recipes.tags.add')"
          @click="adding = true"
        />
      </template>
    </div>
    <p v-if="problem" class="text-sm text-error">{{ problem }}</p>
  </div>
</template>
