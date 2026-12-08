<script setup lang="ts">
import type { NavigationSection } from '~/composables/useNavigation'

defineProps<{
  sections: NavigationSection[]
  label: string
  collapsed?: boolean
  /** Operator Center: section headings in their own color. */
  tone?: 'workspace' | 'operator'
}>()

const { t } = useI18n()
</script>

<template>
  <nav :aria-label="label" class="flex flex-col gap-1">
    <template v-for="section in sections" :key="section.heading ?? 'main'">
      <span
        v-if="section.heading && !collapsed"
        class="mx-3 mt-3.5 mb-1.5 text-xs tracking-[0.06em] text-operator-heading uppercase"
      >
        <!-- Headings are i18n keys declared by the layers. -->
        <!-- eslint-disable-next-line @intlify/vue-i18n/no-dynamic-keys -->
        {{ t(section.heading) }}
      </span>
      <UNavigationMenu
        :items="section.items"
        orientation="vertical"
        color="neutral"
        :collapsed="collapsed"
        :ui="{
          link: [
            'min-h-10 px-3 text-[15px] font-normal text-sidebar-text before:inset-0 before:rounded-[10px]',
            'hover:text-white hover:before:bg-white/5 data-active:font-semibold data-active:text-white',
            tone === 'operator'
              ? 'data-active:before:bg-operator-active'
              : 'data-active:before:bg-sidebar-active',
            // Collapsed: icons centred in the 36 px column, under the letter square of AppSidebarBrand.
            collapsed ? 'justify-center px-0' : '',
          ],
          linkLeadingIcon: 'size-[18px] text-current group-data-active:text-white',
        }"
      />
    </template>
  </nav>
</template>
