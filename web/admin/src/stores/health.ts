import { ref } from 'vue'
import { defineStore } from 'pinia'
import { getHealth, type HealthDto } from '@/api/health'

export const useHealthStore = defineStore('health', () => {
  const health = ref<HealthDto | null>(null)
  const loading = ref(false)
  const error = ref<string | null>(null)

  async function load(): Promise<void> {
    loading.value = true
    error.value = null

    try {
      health.value = await getHealth()
    } catch {
      health.value = null
      error.value = 'Nie udało się połączyć z API.'
    } finally {
      loading.value = false
    }
  }

  return { health, loading, error, load }
})
