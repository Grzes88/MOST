import { defineStore } from 'pinia'
import type { HealthDto } from '~/utils/api/types'

/** API status shown on the sign-in page, so a problem with the API is visible before signing in. */
export const useHealthStore = defineStore('health', () => {
  const api = useApi()
  const health = ref<HealthDto | null>(null)
  const failed = ref(false)

  async function load(): Promise<void> {
    try {
      health.value = await api.health.get()
      failed.value = false
    } catch {
      health.value = null
      failed.value = true
    }
  }

  return { health, failed, load }
})
