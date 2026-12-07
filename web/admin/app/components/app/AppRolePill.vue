<script setup lang="ts">
const { t } = useI18n()
const role = useCurrentRole()
</script>

<template>
  <span
    v-if="role"
    class="inline-flex h-10 items-center rounded-full bg-pill px-3.5 text-sm font-semibold text-highlighted"
  >
    {{ t('shell.rolePill', { role }) }}
  </span>
</template>
