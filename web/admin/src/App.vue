<script setup lang="ts">
import { watch } from 'vue'
import { RouterLink, RouterView, useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { storeToRefs } from 'pinia'
import LanguageSwitcher from '@/components/LanguageSwitcher.vue'
import WorkspaceSwitcher from '@/components/WorkspaceSwitcher.vue'
import { useSessionStore } from '@/stores/session'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const { status, me, isOperator } = storeToRefs(session)

// Session ended (expired, or signed out here or in another tab): back to signing in.
watch(status, (now, before) => {
  if (now === 'signedOut' && before === 'signedIn' && !route.meta.public) {
    void router.replace({ name: 'sign-in', query: { redirect: route.fullPath } })
  }
})
</script>

<template>
  <header class="top-bar">
    <div class="top-bar__start">
      <strong>{{ t('app.title') }}</strong>
      <WorkspaceSwitcher />
      <RouterLink v-if="isOperator" :to="{ name: 'operator-workspaces' }">
        {{ t('operator.center') }}
      </RouterLink>
    </div>
    <div class="top-bar__end">
      <LanguageSwitcher />
      <template v-if="me">
        <span>{{ me.displayName }}</span>
        <button type="button" @click="session.signOut()">{{ t('common.signOut') }}</button>
      </template>
    </div>
  </header>
  <RouterView />
</template>

<style scoped>
.top-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding-block: 0.75rem;
  padding-inline: 1rem;
  border-block-end: 1px solid #ddd;
  font-family: system-ui, sans-serif;
}

.top-bar__start,
.top-bar__end {
  display: flex;
  align-items: center;
  gap: 1rem;
}
</style>
