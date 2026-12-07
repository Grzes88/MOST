<script setup lang="ts">
import type { FormError, FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'
import type { ContentCategory } from '~/utils/api/types'

const props = defineProps<{
  categories: ContentCategory[]
  canEdit: boolean
  canDelete: boolean
  busy?: boolean
}>()

const emit = defineEmits<{
  add: [name: string]
  rename: [category: ContentCategory, name: string]
  reorder: [ids: string[]]
  remove: [category: ContentCategory]
}>()

const { t } = useI18n()

/** Local order, so a drop shows at once; the page saves it and reloads. */
const ordered = ref<ContentCategory[]>([])
watch(
  () => props.categories,
  (value) => (ordered.value = [...value]),
  { immediate: true },
)

function move(from: number, to: number): void {
  moveItem(ordered.value, from, to)
  emit(
    'reorder',
    ordered.value.map((c) => c.id),
  )
}
const drag = useDragReorder(move)

const nameSchema = computed(() => categoryNameSchema(t))
const addSchema = computed(() => z.object({ name: nameSchema.value }))
const addState = reactive({ name: '' })
const addForm = useTemplateRef('addForm')

function onAdd(event: FormSubmitEvent<{ name: string }>): void {
  emit('add', event.data.name)
}

const editing = ref<string | null>(null)
const editName = ref('')
const editError = ref<string | null>(null)

function startEdit(category: ContentCategory): void {
  editing.value = category.id
  editName.value = category.name
  editError.value = null
}

function saveEdit(category: ContentCategory): void {
  const result = nameSchema.value.safeParse(editName.value)
  if (!result.success) {
    editError.value = result.error.issues[0]?.message ?? null
    return
  }
  editing.value = null
  if (result.data !== category.name) {
    emit('rename', category, result.data)
  }
}

defineExpose({
  /** After a successful add: clear the field. */
  resetAdd: () => {
    addState.name = ''
    addForm.value?.clear()
  },
  setAddErrors: (errors: FormError[]) => addForm.value?.setErrors(errors),
})
</script>

<template>
  <div class="flex flex-col gap-4">
    <p class="text-sm text-muted">{{ t('recipes.categories.hint') }}</p>

    <UEmpty
      v-if="ordered.length === 0"
      icon="i-lucide-folder-tree"
      :title="t('recipes.categories.empty')"
    />
    <ol v-else class="flex flex-col divide-y divide-default rounded-md border border-default">
      <li
        v-for="(category, index) in ordered"
        :key="category.id"
        v-bind="canEdit ? drag.target(index) : {}"
        class="flex items-center gap-3 px-3 py-2"
        :class="drag.over.value === index ? 'bg-pill' : ''"
      >
        <RecipeReorderButtons
          v-if="canEdit"
          :index="index"
          :count="ordered.length"
          :grip="drag.handle(index)"
          :disabled="busy"
          :up-label="t('recipes.categories.moveUp', { name: category.name })"
          :down-label="t('recipes.categories.moveDown', { name: category.name })"
          :grip-label="t('recipes.reorder.grip')"
          @move="move"
        />
        <div v-if="editing === category.id" class="flex min-w-0 flex-1 flex-col gap-1">
          <div class="flex flex-wrap gap-2">
            <UInput
              v-model="editName"
              class="min-w-0 flex-1 basis-full sm:basis-auto"
              :aria-label="t('recipes.categories.name')"
              autofocus
              @keydown.enter.prevent="saveEdit(category)"
              @keydown.escape="editing = null"
            />
            <UButton :label="t('recipes.categories.save')" @click="saveEdit(category)" />
            <UButton
              color="neutral"
              variant="ghost"
              :label="t('common.cancel')"
              @click="editing = null"
            />
          </div>
          <p v-if="editError" class="text-sm text-error">{{ editError }}</p>
        </div>
        <template v-else>
          <span class="min-w-0 flex-1 truncate font-medium text-highlighted">{{
            category.name
          }}</span>
          <span class="hidden text-[13px] text-muted sm:inline">{{
            t('recipes.slugPath', { slug: category.slug })
          }}</span>
          <UButton
            v-if="canEdit"
            color="neutral"
            variant="ghost"
            size="md"
            icon="i-lucide-pencil"
            class="max-md:size-11 max-md:justify-center"
            :aria-label="t('recipes.categories.rename', { name: category.name })"
            :disabled="busy"
            @click="startEdit(category)"
          />
          <UButton
            v-if="canDelete"
            color="error"
            variant="ghost"
            size="md"
            icon="i-lucide-trash-2"
            class="max-md:size-11 max-md:justify-center"
            :aria-label="t('recipes.categories.remove', { name: category.name })"
            :disabled="busy"
            @click="emit('remove', category)"
          />
        </template>
      </li>
    </ol>

    <UForm
      v-if="canEdit"
      ref="addForm"
      :schema="addSchema"
      :state="addState"
      class="flex flex-col gap-2 sm:flex-row sm:items-start"
      @submit="onAdd"
    >
      <UFormField name="name" class="min-w-0 flex-1">
        <UInput
          v-model="addState.name"
          class="w-full"
          :placeholder="t('recipes.categories.newPlaceholder')"
          :aria-label="t('recipes.categories.new')"
        />
      </UFormField>
      <UButton
        type="submit"
        icon="i-lucide-plus"
        class="max-sm:justify-center"
        :loading="busy"
        :label="t('recipes.categories.add')"
      />
    </UForm>
  </div>
</template>
