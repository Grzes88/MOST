<script setup lang="ts">
import { onMounted } from 'vue'
import { storeToRefs } from 'pinia'
import { useHealthStore } from '@/stores/health'

const store = useHealthStore()
const { health, loading, error } = storeToRefs(store)

onMounted(() => store.load())
</script>

<template>
  <main class="home">
    <h1>MOST</h1>

    <p v-if="loading">Sprawdzanie stanu API…</p>
    <p v-else-if="error" class="error">{{ error }}</p>
    <dl v-else-if="health">
      <dt>Aplikacja</dt>
      <dd>{{ health.name }}</dd>
      <dt>Wersja</dt>
      <dd>{{ health.version }}</dd>
      <dt>Baza danych</dt>
      <dd>{{ health.database }}</dd>
    </dl>

    <button type="button" :disabled="loading" @click="store.load()">Odśwież</button>
  </main>
</template>

<style scoped>
.home {
  font-family: system-ui, sans-serif;
  max-width: 32rem;
  margin: 4rem auto;
  padding: 0 1rem;
}

dl {
  display: grid;
  grid-template-columns: max-content 1fr;
  gap: 0.25rem 1rem;
}

dt {
  font-weight: 600;
}

dd {
  margin: 0;
}

.error {
  color: #b00020;
}
</style>
