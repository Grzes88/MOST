<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { ApiError } from '@/api/errors'
import ApiStatus from '@/components/ApiStatus.vue'
import { safeRedirect } from '@/router/redirect'
import { useSessionStore } from '@/stores/session'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const session = useSessionStore()

const email = ref('')
const password = ref('')
const submitting = ref(false)
const error = ref<string | null>(null)

async function submit(): Promise<void> {
  submitting.value = true
  error.value = null
  try {
    await session.signIn(email.value, password.value)
    // Only internal paths: an external ?redirect= cannot send the user to another site.
    await router.replace(safeRedirect(route.query.redirect))
  } catch (e) {
    error.value =
      e instanceof ApiError && e.response.reason ? e.response.reason : t('errors.network')
  } finally {
    submitting.value = false
    password.value = ''
  }
}
</script>

<template>
  <main class="sign-in">
    <h1>{{ t('signIn.title') }}</h1>
    <form class="sign-in__form" @submit.prevent="submit">
      <label>
        <span>{{ t('signIn.email') }}</span>
        <input v-model="email" type="email" autocomplete="username" required />
      </label>
      <label>
        <span>{{ t('signIn.password') }}</span>
        <input v-model="password" type="password" autocomplete="current-password" required />
      </label>
      <p v-if="error" class="sign-in__error" role="alert">{{ error }}</p>
      <button type="submit" :disabled="submitting">{{ t('signIn.submit') }}</button>
    </form>
    <ApiStatus />
  </main>
</template>

<style scoped>
.sign-in {
  max-inline-size: 22rem;
  margin-block: 4rem;
  margin-inline: auto;
  padding-inline: 1rem;
}

.sign-in__form {
  display: grid;
  gap: 1rem;
}

.sign-in__form label {
  display: grid;
  gap: 0.25rem;
}

.sign-in__error {
  margin: 0;
  color: #b00020;
}
</style>
