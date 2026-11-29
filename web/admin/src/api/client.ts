import { currentLocale } from '@/i18n'

/** Error response of the MOST API; `reason` is already translated to the requested language. */
export interface ApiErrorResponse {
  code: string
  reason: string
  errors: Record<string, string[]> | null
  traceId: string
  statusCode: number
}

export class ApiError extends Error {
  constructor(readonly response: ApiErrorResponse) {
    super(response.code)
    this.name = 'ApiError'
  }
}

export async function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  const init: RequestInit = {
    headers: { 'Accept-Language': currentLocale() },
  }
  if (signal) {
    init.signal = signal
  }

  const response = await fetch(path, init)

  if (!response.ok) {
    throw new ApiError((await response.json()) as ApiErrorResponse)
  }

  return (await response.json()) as T
}
