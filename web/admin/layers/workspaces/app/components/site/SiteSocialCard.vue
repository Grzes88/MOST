<script setup lang="ts">
import { socialPlatforms, type SocialPlatform } from '~/utils/api/types'
import type { SiteFormState } from '../../utils/siteForm'

defineProps<{ disabled?: boolean }>()
const state = defineModel<SiteFormState>({ required: true })

const { t } = useI18n()

const platforms: Record<SocialPlatform, { icon: string; label: () => string }> = {
  youTube: { icon: 'i-lucide-youtube', label: () => t('site.social.youTube') },
  instagram: { icon: 'i-lucide-instagram', label: () => t('site.social.instagram') },
  facebook: { icon: 'i-lucide-facebook', label: () => t('site.social.facebook') },
  tikTok: { icon: 'i-lucide-music-2', label: () => t('site.social.tikTok') },
  pinterest: { icon: 'i-lucide-pin', label: () => t('site.social.pinterest') },
}
</script>

<template>
  <UCard :ui="{ header: 'flex flex-col' }">
    <template #header>
      <h2 class="text-[17px] font-semibold text-highlighted">{{ t('site.social.title') }}</h2>
      <p class="text-sm text-muted">{{ t('site.social.description') }}</p>
    </template>
    <div class="flex flex-col gap-4">
      <UFormField
        v-for="platform in socialPlatforms"
        :key="platform"
        :label="platforms[platform].label()"
        :name="`socialLinks.${platform}`"
      >
        <UInput
          v-model="state.socialLinks[platform]"
          type="url"
          inputmode="url"
          :icon="platforms[platform].icon"
          :placeholder="`https://${socialDomains[platform][0]}/…`"
          class="w-full"
          :disabled="disabled"
        />
      </UFormField>
    </div>
  </UCard>
</template>
