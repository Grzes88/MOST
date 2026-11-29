import { ref } from 'vue'
import { defineStore } from 'pinia'
import { ApiError } from '@/api/client'
import { getHealth, type HealthDto } from '@/api/health'

export const useHealthStore = defineStore('health', () => {
  const health = ref<HealthDto | null>(null)
  const loading = ref(false)
  const failed = ref(false)
  /** Translated reason from the API, or null when the API could not be reached. */
  const errorReason = ref<string | null>(null)
  const checkedAt = ref<Date | null>(null)
  const checks = ref(0)

  async function load(): Promise<void> {
    loading.value = true
    failed.value = false
    errorReason.value = null

    try {
      health.value = await getHealth()
      checkedAt.value = new Date()
      checks.value++
    } catch (error) {
      health.value = null
      failed.value = true
      errorReason.value = error instanceof ApiError ? error.response.reason : null
    } finally {
      loading.value = false
    }
  }

  return { health, loading, failed, errorReason, checkedAt, checks, load }
})
