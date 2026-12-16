<script setup lang="ts">
// A MOST photo: WebP variants 400/800/1600 through srcset, alt text from MOST. Without a photo the frame stays a
// neutral background without text (the parent gives it its size and shape).
import type { ImageView } from '~~/lib/blog/view'

withDefaults(defineProps<{ image: ImageView | null; sizes: string; eager?: boolean }>(), {
  eager: false,
})
</script>

<template>
  <div class="photo">
    <img
      v-if="image"
      :src="image.src"
      :srcset="image.srcset"
      :sizes="sizes"
      :width="image.width"
      :height="image.height"
      :alt="image.alt"
      :loading="eager ? 'eager' : 'lazy'"
      :fetchpriority="eager ? 'high' : undefined"
      decoding="async"
    />
  </div>
</template>
