import { flushPromises } from '@vue/test-utils'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { beforeEach, describe, expect, it } from 'vitest'
import PasswordPage from '~/pages/account/password.vue'
import { ApiError } from '~/utils/api/errors'
import { fakeApi, fieldText, resetFakeApi, usePolish } from './support/fakeApi'

mockNuxtImport('useApi', () => () => fakeApi)

async function fill(wrapper: Awaited<ReturnType<typeof mountSuspended>>, values: string[]) {
  const inputs = wrapper.findAll('input[type="password"]')
  for (const [index, value] of values.entries()) {
    await inputs[index]!.setValue(value)
  }
  await wrapper.find('form').trigger('submit')
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}

describe('account/password', () => {
  beforeEach(async () => {
    resetFakeApi()
    await usePolish()
  })

  it('renders the form', async () => {
    const wrapper = await mountSuspended(PasswordPage)

    expect(wrapper.find('h1').text()).toBe('Zmiana hasła')
    expect(wrapper.findAll('input[type="password"]')).toHaveLength(3)
  })

  it('sends the current and the new password', async () => {
    fakeApi.account.changePassword.mockResolvedValue(undefined)
    const wrapper = await mountSuspended(PasswordPage)

    await fill(wrapper, ['Old-pass1!', 'New-pass1!', 'New-pass1!'])

    expect(fakeApi.account.changePassword).toHaveBeenCalledWith({
      currentPassword: 'Old-pass1!',
      newPassword: 'New-pass1!',
    })
  })

  it('does not call the API when the new passwords differ', async () => {
    const wrapper = await mountSuspended(PasswordPage)

    await fill(wrapper, ['Old-pass1!', 'New-pass1!', 'Other-pass1!'])

    expect(fakeApi.account.changePassword).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Hasła nie są takie same.')
  })

  it('shows a wrong current password at its field', async () => {
    fakeApi.account.changePassword.mockRejectedValue(
      new ApiError({
        code: 'identity.current_password_invalid',
        reason: 'Obecne hasło jest nieprawidłowe.',
        errors: null,
        traceId: 't',
        statusCode: 400,
      }),
    )
    const wrapper = await mountSuspended(PasswordPage)

    await fill(wrapper, ['Wrong-pass1!', 'New-pass1!', 'New-pass1!'])

    const field = fieldText(wrapper.element, 'currentPassword')
    expect(wrapper.text()).toContain('Obecne hasło jest nieprawidłowe.')
    expect(field).toContain('Obecne hasło jest nieprawidłowe.')
  })
})
