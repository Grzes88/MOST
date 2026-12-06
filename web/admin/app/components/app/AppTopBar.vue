<script setup lang="ts">
const { t } = useI18n()
</script>

<template>
  <div
    class="flex min-h-16 flex-wrap items-center gap-3 border-b border-default bg-default px-4 py-3 sm:px-8"
  >
    <UDashboardSidebarCollapse class="lg:hidden" />
    <span class="text-[13px] text-muted">{{ t('shell.workspace') }}</span>
    <WorkspaceSwitcher />
    <div class="ms-auto flex items-center gap-2">
      <AppRolePill />
      <AppUserMenu />
    </div>
  </div>
</template>
