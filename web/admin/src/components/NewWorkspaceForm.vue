<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { createWorkspace, type OperatorUser } from '@/api/operator'
import OwnerPicker from '@/components/OwnerPicker.vue'
import { useApiError } from '@/composables/useApiError'
import { supportedLocales, type Locale } from '@/i18n'
import { slugify } from '@/utils/slug'

const emit = defineEmits<{ created: [id: string] }>()
const { t } = useI18n()
const error = useApiError()

const name = ref('')
const slug = ref('')
const slugEdited = ref(false)
const industry = ref('')
const defaultLanguage = ref<Locale>('pl')
const isDemo = ref(false)
const owner = ref<OperatorUser | null>(null)
const busy = ref(false)

const languageNames = computed<Record<Locale, string>>(() => ({
  pl: t('language.pl'),
  en: t('language.en'),
}))

// The address follows the name until the operator edits it.
watch(name, (value) => {
  if (!slugEdited.value) {
    slug.value = slugify(value)
  }
})

async function submit(): Promise<void> {
  if (!owner.value) {
    return
  }
  busy.value = true
  error.clear()
  try {
    const id = await createWorkspace({
      name: name.value,
      slug: slug.value,
      industry: industry.value.trim() || null,
      defaultLanguage: defaultLanguage.value,
      isDemo: isDemo.value,
      ownerUserId: owner.value.id,
    })
    emit('created', id)
  } catch (e) {
    error.show(e)
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <form class="new-workspace" @submit.prevent="submit">
    <h2>{{ t('operator.newWorkspace') }}</h2>
    <label>
      <span>{{ t('operator.name') }}</span>
      <input v-model="name" required />
    </label>
    <label>
      <span>{{ t('operator.slug') }}</span>
      <input v-model="slug" required @input="slugEdited = true" />
    </label>
    <label>
      <span>{{ t('operator.industry') }}</span>
      <input v-model="industry" />
    </label>
    <label>
      <span>{{ t('operator.language') }}</span>
      <select v-model="defaultLanguage">
        <option v-for="code in supportedLocales" :key="code" :value="code">
          {{ languageNames[code] }}
        </option>
      </select>
    </label>
    <label class="new-workspace__inline">
      <input v-model="isDemo" type="checkbox" />
      <span>{{ t('operator.demo') }}</span>
    </label>
    <OwnerPicker v-model="owner" />
    <p v-if="error.message.value" class="error" role="alert">{{ error.message.value }}</p>
    <button type="submit" :disabled="busy || !owner">{{ t('operator.create') }}</button>
  </form>
</template>

<style scoped>
.new-workspace {
  display: grid;
  gap: 0.75rem;
  max-inline-size: 32rem;
  padding-block: 1rem;
  padding-inline: 1rem;
  border: 1px solid #ddd;
}

.new-workspace label {
  display: grid;
  gap: 0.25rem;
}

.new-workspace .new-workspace__inline {
  display: flex;
  align-items: center;
  gap: 0.5rem;
}

.error {
  color: #b00020;
}
</style>
