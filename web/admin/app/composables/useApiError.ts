import { ApiError } from '~/utils/api/errors'

/** The translated reason (and field messages) of a failed API call, ready to show or to put in a toast. */
export function useApiError() {
  const { t } = useI18n()
  const toast = useToast()
  const message = ref<string | null>(null)

  function describe(error: unknown): string {
    if (error instanceof ApiError && error.response.reason) {
      const fields = Object.values(error.response.errors ?? {}).flat()
      return [error.response.reason, ...fields].join(' ')
    }
    return t('errors.network')
  }

  function show(error: unknown): void {
    message.value = describe(error)
  }

  function notify(error: unknown): void {
    toast.add({ title: describe(error), color: 'error', icon: 'i-lucide-circle-alert' })
  }

  function clear(): void {
    message.value = null
  }

  return { message, describe, show, notify, clear }
}
