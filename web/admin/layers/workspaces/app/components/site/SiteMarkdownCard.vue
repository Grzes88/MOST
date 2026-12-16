<script setup lang="ts">
// A Markdown text of the blog ("O blogu", privacy policy): a plain text field and a preview rendered by the
// shared parser (web/shared/markdown) through h(), never as HTML.
const props = defineProps<{
  title: string
  description: string
  name: string
  max: number
  disabled?: boolean
}>()
const text = defineModel<string>({ required: true })

const { t, n } = useI18n()
const mode = ref<'edit' | 'preview'>('edit')
const tabs = computed(() => [
  { label: t('site.markdown.edit'), value: 'edit', icon: 'i-lucide-pencil' },
  { label: t('site.markdown.preview'), value: 'preview', icon: 'i-lucide-eye' },
])
const tooLong = computed(() => text.value.length > props.max)
</script>

<template>
  <UCard :ui="{ header: 'flex flex-wrap items-center justify-between gap-3' }">
    <template #header>
      <div class="flex min-w-0 flex-col">
        <h2 class="text-[17px] font-semibold text-highlighted">{{ title }}</h2>
        <p class="text-sm text-muted">{{ description }}</p>
      </div>
      <UTabs
        v-model="mode"
        :items="tabs"
        :content="false"
        size="sm"
        :aria-label="t('site.markdown.modeOf', { name: title })"
      />
    </template>

    <UFormField :name="name" :label="title" :ui="{ label: 'sr-only' }">
      <UTextarea
        v-show="mode === 'edit'"
        v-model="text"
        :rows="10"
        autoresize
        :maxrows="30"
        :disabled="disabled"
        class="w-full font-mono"
        :data-testid="`${name}-input`"
      />
      <div
        v-show="mode === 'preview'"
        class="min-h-40 rounded-md border border-default p-4"
        :data-testid="`${name}-preview`"
      >
        <MostMarkdown
          v-if="text.trim()"
          :source="text"
          class="flex flex-col gap-3 text-[15px] text-default [&_a]:text-primary [&_a]:underline [&_h2]:font-display [&_h2]:text-xl [&_h2]:font-semibold [&_h2]:text-highlighted [&_h3]:text-[17px] [&_h3]:font-semibold [&_h3]:text-highlighted [&_ol]:list-decimal [&_ol]:ps-5 [&_ul]:list-disc [&_ul]:ps-5"
        />
        <p v-else class="text-sm text-muted">{{ t('site.markdown.empty') }}</p>
      </div>
      <template #hint>
        <span :class="tooLong ? 'text-error' : 'text-muted'">
          {{
            t('site.markdown.count', { count: n(text.length, 'integer'), max: n(max, 'integer') })
          }}
        </span>
      </template>
    </UFormField>
  </UCard>
</template>
