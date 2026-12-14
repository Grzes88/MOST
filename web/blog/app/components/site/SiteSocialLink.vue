<script setup lang="ts">
import type { SocialNetwork } from '~~/lib/blog/view'

const props = defineProps<{ network: SocialNetwork; url: string }>()
const { t } = useI18n()

const label = computed(() => {
  switch (props.network) {
    case 'youTube':
      return t('site.social.youTube')
    case 'instagram':
      return t('site.social.instagram')
    case 'facebook':
      return t('site.social.facebook')
    case 'tikTok':
      return t('site.social.tikTok')
    case 'pinterest':
      return t('site.social.pinterest')
  }
  return ''
})
</script>

<template>
  <a :href="url" rel="me noopener" target="_blank">{{ label }}</a>
</template>
