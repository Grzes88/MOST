<script setup lang="ts">
const route = useRoute()
const session = useSessionStore()

// Session ended (expired, or signed out here or in another tab): back to signing in.
watch(
  () => session.status,
  (now, before) => {
    if (now === 'signedOut' && before === 'signedIn' && !route.meta.public) {
      void navigateTo(
        { path: useMostLink('auth.signIn'), query: { redirect: route.fullPath } },
        { replace: true },
      )
    }
  },
)
</script>

<template>
  <UApp :toaster="{ position: 'top-right' }">
    <NuxtLayout>
      <NuxtPage />
    </NuxtLayout>
  </UApp>
</template>
