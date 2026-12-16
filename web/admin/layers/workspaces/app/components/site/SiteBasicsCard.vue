<script setup lang="ts">
import type { SiteFormState } from '../../utils/siteForm'

defineProps<{ domain: string | null; disabled?: boolean }>()
const state = defineModel<SiteFormState>({ required: true })

const { t, n } = useI18n()

const validColor = computed(() => ACCENT_PATTERN.test(state.value.accentColor.trim()))
const contrast = computed(() =>
  validColor.value ? contrastWithWhite(state.value.accentColor.trim()) : null,
)
</script>

<template>
  <UCard :ui="{ header: 'text-[17px] font-semibold' }">
    <template #header>{{ t('site.basics.title') }}</template>
    <div class="flex flex-col gap-4">
      <UFormField :label="t('site.basics.displayName')" name="displayName" required>
        <UInput v-model="state.displayName" class="w-full" :disabled="disabled" />
      </UFormField>
      <UFormField :label="t('site.basics.tagline')" name="tagline">
        <UInput v-model="state.tagline" class="w-full" :disabled="disabled" />
      </UFormField>

      <UFormField
        :label="t('site.basics.accentColor')"
        name="accentColor"
        :help="t('site.basics.accentHelp')"
      >
        <div class="flex flex-wrap items-center gap-3">
          <UInput
            v-model="state.accentColor"
            class="w-36 font-mono"
            :disabled="disabled"
            spellcheck="false"
            autocomplete="off"
          />
          <span
            v-if="validColor"
            data-testid="accent-preview"
            class="inline-flex min-h-11 items-center rounded-md px-4 text-sm font-semibold text-white"
            :style="{ backgroundColor: state.accentColor.trim() }"
          >
            {{ t('site.basics.accentSample') }}
          </span>
          <span v-if="contrast !== null" class="text-sm text-muted" data-testid="accent-contrast">
            {{
              t('site.basics.contrast', {
                ratio: n(Math.floor(contrast * 10) / 10, {
                  minimumFractionDigits: 1,
                  maximumFractionDigits: 1,
                }),
              })
            }}
          </span>
        </div>
      </UFormField>

      <UFormField
        :label="t('site.basics.contactEmail')"
        name="contactEmail"
        :hint="t('site.basics.contactEmailHint')"
      >
        <UInput
          v-model="state.contactEmail"
          type="email"
          autocomplete="email"
          class="w-full"
          :disabled="disabled"
        />
      </UFormField>

      <UFormField
        :label="t('site.basics.domain')"
        name="domain"
        :hint="t('site.basics.domainHint')"
        :help="domain ? undefined : t('site.basics.noDomain')"
      >
        <UInput
          :model-value="domain ?? ''"
          readonly
          disabled
          class="w-full"
          data-testid="domain"
          icon="i-lucide-globe"
        />
      </UFormField>
    </div>
  </UCard>
</template>
