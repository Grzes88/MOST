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

  get status(): number {
    return this.response.statusCode
  }
}

/** Builds an ApiError from a failed response; tolerates bodies that are not the standard format. */
export async function toApiError(response: Response): Promise<ApiError> {
  try {
    const body = (await response.json()) as Partial<ApiErrorResponse>
    if (typeof body.code === 'string' && typeof body.reason === 'string') {
      return new ApiError({
        code: body.code,
        reason: body.reason,
        errors: body.errors ?? null,
        traceId: body.traceId ?? '',
        statusCode: response.status,
      })
    }
  } catch {
    // Not JSON: fall through to a generic error.
  }
  return new ApiError({
    code: 'common.unexpected',
    reason: '',
    errors: null,
    traceId: '',
    statusCode: response.status,
  })
}
