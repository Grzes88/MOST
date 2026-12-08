import { flushPromises } from '@vue/test-utils'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import SignInPage from '~/pages/sign-in.vue'
import { ApiError } from '~/utils/api/errors'
import { fakeApi, resetFakeApi, usePolish } from './support/fakeApi'

const { navigate } = vi.hoisted(() => ({ navigate: vi.fn() }))
mockNuxtImport('useApi', () => () => fakeApi)
mockNuxtImport('navigateTo', () => navigate)

async function submit(wrapper: Awaited<ReturnType<typeof mountSuspended>>) {
  await wrapper.find('input[type="email"]').setValue('anna@example.com')
  await wrapper.find('input[type="password"]').setValue('secret')
  await wrapper.find('form').trigger('submit')
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}

describe('sign-in', () => {
  beforeEach(async () => {
    resetFakeApi()
    navigate.mockReset()
    await usePolish()
  })

  it('renders the form and the API status', async () => {
    const wrapper = await mountSuspended(SignInPage)
    await flushPromises()

    expect(wrapper.find('h1').text()).toBe('Logowanie')
    expect(wrapper.text()).toContain('API 0.3.0')
  })

  it('signs in and goes to the safe redirect target', async () => {
    fakeApi.session.signIn.mockResolvedValue(undefined)
    const wrapper = await mountSuspended(SignInPage, {
      route: '/logowanie?redirect=/moja-kuchnia/zespol',
    })

    await submit(wrapper)

    expect(fakeApi.session.signIn).toHaveBeenCalledWith('anna@example.com', 'secret')
    expect(navigate).toHaveBeenCalledWith('/moja-kuchnia/zespol', { replace: true })
  })

  it('never redirects to another site', async () => {
    fakeApi.session.signIn.mockResolvedValue(undefined)
    const wrapper = await mountSuspended(SignInPage, {
      route: '/logowanie?redirect=//evil.example',
    })

    await submit(wrapper)

    expect(navigate).toHaveBeenCalledWith('/', { replace: true })
  })

  it('shows the reason from the API', async () => {
    fakeApi.session.signIn.mockRejectedValue(
      new ApiError({
        code: 'identity.invalid_credentials',
        reason: 'Nieprawidłowy e-mail lub hasło.',
        errors: null,
        traceId: 't',
        statusCode: 401,
      }),
    )
    const wrapper = await mountSuspended(SignInPage)

    await submit(wrapper)

    expect(wrapper.find('[role="alert"]').text()).toContain('Nieprawidłowy e-mail lub hasło.')
    // (The global middleware also navigates while the test mounts the page; the form itself must not.)
    expect(navigate).not.toHaveBeenCalledWith(expect.anything(), { replace: true })
  })
})
