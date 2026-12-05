<script setup lang="ts">
import { ref } from 'vue'
import { RouterLink } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { createUser } from '@/api/operator'
import { useApiError } from '@/composables/useApiError'

const { t } = useI18n()
const error = useApiError()

const email = ref('')
const displayName = ref('')
const password = ref('')
const busy = ref(false)
const created = ref<string | null>(null)

async function submit(): Promise<void> {
  busy.value = true
  error.clear()
  created.value = null
  try {
    await createUser({
      email: email.value,
      displayName: displayName.value,
      password: password.value,
    })
    created.value = email.value
    email.value = ''
    displayName.value = ''
  } catch (e) {
    error.show(e)
  } finally {
    // The temporary password is handed over outside the panel; it is not kept here.
    password.value = ''
    busy.value = false
  }
}
</script>

<template>
  <main class="page">
    <RouterLink :to="{ name: 'operator-workspaces' }">{{
      t('operator.backToWorkspaces')
    }}</RouterLink>
    <h1>{{ t('operator.newUser') }}</h1>
    <p>{{ t('operator.newUserHint') }}</p>

    <form class="new-user" @submit.prevent="submit">
      <label>
        <span>{{ t('operator.userEmail') }}</span>
        <input v-model="email" type="email" autocomplete="off" required />
      </label>
      <label>
        <span>{{ t('operator.displayName') }}</span>
        <input v-model="displayName" autocomplete="off" required />
      </label>
      <label>
        <span>{{ t('operator.temporaryPassword') }}</span>
        <input v-model="password" type="password" autocomplete="new-password" required />
      </label>
      <p v-if="error.message.value" class="error" role="alert">{{ error.message.value }}</p>
      <p v-if="created" class="success" role="status">
        {{ t('operator.userCreated', { email: created }) }}
      </p>
      <button type="submit" :disabled="busy">{{ t('operator.createUser') }}</button>
    </form>
  </main>
</template>

<style scoped>
.page {
  padding-block: 1.5rem;
  padding-inline: 1.5rem;
}

.new-user {
  display: grid;
  gap: 0.75rem;
  max-inline-size: 28rem;
}

.new-user label {
  display: grid;
  gap: 0.25rem;
}

.error {
  color: #b00020;
}

.success {
  color: #1b5e20;
}
</style>
