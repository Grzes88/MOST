<script setup lang="ts">
import type { OperatorUser } from '~/utils/api/types'

const props = defineProps<{
  /** Finds people by e-mail or name; given by the page (components do not call the API). */
  search: (term: string) => Promise<OperatorUser[]>
}>()
const owner = defineModel<OperatorUser | undefined>({ required: true })

const { t } = useI18n()
const term = ref('')
const results = ref<OperatorUser[]>([])
const loading = ref(false)
const failed = ref(false)

let latest = 0
let timer: ReturnType<typeof setTimeout> | undefined

async function find(value: string): Promise<void> {
  const call = ++latest
  if (value.trim().length < 2) {
    results.value = []
    return
  }
  loading.value = true
  try {
    const found = await props.search(value)
    if (call === latest) {
      results.value = found
      failed.value = false
    }
  } catch {
    if (call === latest) {
      results.value = []
      failed.value = true
    }
  } finally {
    if (call === latest) {
      loading.value = false
    }
  }
}

// Searches a moment after the operator stops typing.
watch(term, (value) => {
  clearTimeout(timer)
  timer = setTimeout(() => void find(value), 250)
})
onBeforeUnmount(() => clearTimeout(timer))

/** The chosen person stays in the list even when the next search does not find them. */
const items = computed(() => {
  const list =
    owner.value && !results.value.some((u) => u.id === owner.value?.id)
      ? [owner.value, ...results.value]
      : results.value
  return list.map((user) => ({
    value: user,
    label: t('operator.workspaces.userOption', { name: user.displayName, email: user.email }),
  }))
})
</script>

<template>
  <div class="flex flex-col gap-1">
    <USelectMenu
      v-model="owner"
      v-model:search-term="term"
      :items="items"
      value-key="value"
      by="id"
      ignore-filter
      :loading="loading"
      :placeholder="t('operator.workspaces.ownerPlaceholder')"
      :search-input="{ placeholder: t('operator.workspaces.searchUsers') }"
      class="w-full"
    >
      <template #empty>
        {{
          term.trim().length < 2
            ? t('operator.workspaces.typeToSearch')
            : t('operator.workspaces.noUsers')
        }}
      </template>
    </USelectMenu>
    <p v-if="failed" class="text-sm text-error" role="alert">{{ t('errors.network') }}</p>
  </div>
</template>
