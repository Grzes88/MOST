import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { ApiError } from '@/api/errors'

/** The translated reason (and field messages) of a failed API call, ready to show. */
export function useApiError() {
  const { t } = useI18n()
  const message = ref<string | null>(null)

  function show(error: unknown): void {
    if (error instanceof ApiError && error.response.reason) {
      const fields = Object.values(error.response.errors ?? {}).flat()
      message.value = [error.response.reason, ...fields].join(' ')
    } else {
      message.value = t('errors.network')
    }
  }

  function clear(): void {
    message.value = null
  }

  return { message, show, clear }
}
