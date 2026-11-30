import { ref } from 'vue'
import { defineStore } from 'pinia'
import { getHealth, type HealthDto } from '@/api/health'

/** API status shown on the sign-in page, so a problem with the API is visible before signing in. */
export const useHealthStore = defineStore('health', () => {
  const health = ref<HealthDto | null>(null)
  const failed = ref(false)

  async function load(): Promise<void> {
    try {
      health.value = await getHealth()
      failed.value = false
    } catch {
      health.value = null
      failed.value = true
    }
  }

  return { health, failed, load }
})
