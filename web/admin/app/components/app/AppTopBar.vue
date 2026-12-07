<script setup lang="ts">
const { t } = useI18n()
</script>

<template>
  <!-- One row on every width: below lg the menu button opens the sidebar as a drawer, from lg it collapses it. -->
  <div
    class="flex min-h-16 items-center gap-2 border-b border-default bg-default px-3 py-3 sm:gap-3 sm:px-8"
  >
    <UDashboardSidebarToggle data-testid="menu-toggle" class="-ms-1 shrink-0" />
    <UDashboardSidebarCollapse data-testid="sidebar-collapse" class="-ms-1 shrink-0" />
    <span class="hidden shrink-0 text-[13px] text-muted sm:inline">{{ t('shell.workspace') }}</span>
    <div class="flex min-w-0 flex-1 sm:flex-none">
      <WorkspaceSwitcher />
    </div>
    <div class="ms-auto flex shrink-0 items-center gap-2">
      <!-- Below sm the role moves into the user menu. -->
      <div class="hidden sm:flex">
        <AppRolePill />
      </div>
      <AppUserMenu />
    </div>
  </div>
</template>
