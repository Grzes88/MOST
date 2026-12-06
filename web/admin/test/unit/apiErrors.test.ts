import { describe, expect, it } from 'vitest'
import { ApiError } from '~/utils/api/errors'
import { apiFieldErrors } from '~/utils/apiErrors'

const apiError = (code: string, reason: string, errors: Record<string, string[]> | null = null) =>
  new ApiError({ code, reason, errors, traceId: 't', statusCode: 400 })

describe('apiFieldErrors', () => {
  it('returns the validation errors of the API by field', () => {
    const error = apiError('common.validation', 'Invalid.', {
      newPassword: ['Too short.', 'Needs a digit.'],
    })

    expect(apiFieldErrors(error)).toEqual([
      { name: 'newPassword', message: 'Too short.' },
      { name: 'newPassword', message: 'Needs a digit.' },
    ])
  })

  it('puts a business error at its field by code', () => {
    const error = apiError('identity.current_password_invalid', 'Wrong password.')

    expect(
      apiFieldErrors(error, { 'identity.current_password_invalid': 'currentPassword' }),
    ).toEqual([{ name: 'currentPassword', message: 'Wrong password.' }])
  })

  it('returns nothing for errors without a field', () => {
    expect(apiFieldErrors(apiError('common.unexpected', 'Oops.'))).toEqual([])
    expect(apiFieldErrors(new TypeError('Failed to fetch'))).toEqual([])
  })
})
