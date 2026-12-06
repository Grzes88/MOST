import { ApiError } from './api/errors'

export interface FieldError {
  name: string
  message: string
}

/**
 * Field messages of a failed API call for `form.setErrors`: validation errors by field name (`errors` of the API,
 * already translated), and business errors by code (e.g. `identity.current_password_invalid` → `currentPassword`).
 * Errors without a field are not returned; show them with useApiError().
 */
export function apiFieldErrors(
  error: unknown,
  fieldsByCode: Record<string, string> = {},
): FieldError[] {
  if (!(error instanceof ApiError)) {
    return []
  }
  const { code, reason, errors } = error.response
  const result: FieldError[] = []
  // The API already names fields in camelCase, as in the request body.
  for (const [name, messages] of Object.entries(errors ?? {})) {
    for (const message of messages) {
      result.push({ name, message })
    }
  }
  const field = fieldsByCode[code]
  if (field && reason && !result.some((e) => e.name === field)) {
    result.push({ name: field, message: reason })
  }
  return result
}
