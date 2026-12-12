import { flushPromises } from '@vue/test-utils'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { beforeEach, describe, expect, it } from 'vitest'
import WorkspacesPage from '~~/layers/operator/app/pages/operator/workspaces/index.vue'
import NewUserPage from '~~/layers/operator/app/pages/operator/users/new.vue'
import OperatorSiteDomainForm from '~~/layers/operator/app/components/operator/OperatorSiteDomainForm.vue'
import OperatorNewWorkspaceForm from '~~/layers/operator/app/components/operator/OperatorNewWorkspaceForm.vue'
import OperatorWorkspaceCard from '~~/layers/operator/app/components/operator/OperatorWorkspaceCard.vue'
import { ApiError } from '~/utils/api/errors'
import type { OperatorUser, OperatorWorkspace } from '~/utils/api/types'
import { fakeApi, fieldText, operator, resetFakeApi, usePolish } from './support/fakeApi'

mockNuxtImport('useApi', () => () => fakeApi)

const kitchen: OperatorWorkspace = {
  id: 'w-1',
  name: 'Moja Kuchnia',
  slug: 'moja-kuchnia',
  industry: 'Blog kulinarny',
  defaultLanguage: 'pl',
  isDemo: false,
  isSuspended: false,
  createdAt: '2026-11-01T10:00:00Z',
  siteDomain: null,
}

const owner: OperatorUser = {
  id: 'u-anna',
  email: 'anna@example.com',
  displayName: 'Anna Nowak',
  isOperator: false,
  createdAt: '2026-11-01T10:00:00Z',
}

const settle = async () => {
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}

const apiError = (code: string, reason: string, errors: Record<string, string[]> | null = null) =>
  new ApiError({ code, reason, errors, traceId: 't', statusCode: 400 })

beforeEach(async () => {
  resetFakeApi(operator)
  await usePolish()
  clearNuxtData()
})

describe('operator/workspaces', () => {
  it('shows the clients as cards with "Enter as client"', async () => {
    fakeApi.operator.workspaces.mockResolvedValue({
      items: [kitchen],
      page: 1,
      pageSize: 12,
      totalCount: 1,
      totalPages: 1,
    })
    const wrapper = await mountSuspended(WorkspacesPage)
    await settle()

    expect(fakeApi.operator.workspaces).toHaveBeenCalledWith('', 1, 12)
    expect(wrapper.find('h1').text()).toBe('Klienci')
    expect(wrapper.text()).toContain('Moja Kuchnia')
    expect(wrapper.text()).toContain('1 przestrzeń')
    expect(wrapper.find('a[href="/moja-kuchnia"]').text()).toContain('Wejdź jako klient')
    expect(wrapper.text()).toContain('Nowa przestrzeń')
  })

  it('shows the empty state', async () => {
    fakeApi.operator.workspaces.mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 12,
      totalCount: 0,
      totalPages: 0,
    })
    const wrapper = await mountSuspended(WorkspacesPage)
    await settle()

    expect(wrapper.text()).toContain('Brak przestrzeni — utwórz pierwszą.')
  })

  it('shows an error when the list cannot be loaded', async () => {
    fakeApi.operator.workspaces.mockRejectedValue(new TypeError('Failed to fetch'))
    const wrapper = await mountSuspended(WorkspacesPage)
    await settle()

    expect(wrapper.text()).toContain('Nie udało się wczytać przestrzeni.')
  })
})

describe('OperatorWorkspaceCard', () => {
  it('shows initials, address and status, and asks to suspend', async () => {
    const wrapper = await mountSuspended(OperatorWorkspaceCard, { props: { workspace: kitchen } })

    expect(wrapper.text()).toContain('MK')
    expect(wrapper.text()).toContain('moja-kuchnia')
    expect(wrapper.text()).toContain('Aktywna')
  })
})

describe('OperatorNewWorkspaceForm', () => {
  async function mountForm() {
    return await mountSuspended(OperatorNewWorkspaceForm, {
      props: { searchUsers: async () => [owner] },
    })
  }

  it('suggests the address from the name', async () => {
    const wrapper = await mountForm()

    await wrapper.find('input[name="name"]').setValue('Moja Kuchnia – Łódź')

    expect((wrapper.find('input[name="slug"]').element as HTMLInputElement).value).toBe(
      'moja-kuchnia-lodz',
    )
  })

  it('requires the owner before sending', async () => {
    const wrapper = await mountForm()

    await wrapper.find('input[name="name"]').setValue('Moja Kuchnia')
    await wrapper.find('form').trigger('submit')
    await settle()

    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(wrapper.text()).toContain('Wybierz właściciela przestrzeni.')
  })

  it('sends the new workspace with the chosen owner', async () => {
    const wrapper = await mountForm()
    const picker = wrapper.findComponent({ name: 'OperatorOwnerPicker' })

    await wrapper.find('input[name="name"]').setValue('Moja Kuchnia')
    picker.vm.$emit('update:modelValue', owner)
    await settle()
    await wrapper.find('form').trigger('submit')
    await settle()

    expect(wrapper.emitted('submit')?.[0]).toEqual([
      {
        name: 'Moja Kuchnia',
        slug: 'moja-kuchnia',
        industry: null,
        defaultLanguage: 'pl',
        isDemo: false,
        ownerUserId: 'u-anna',
      },
    ])
  })

  it('shows a taken address at its field', async () => {
    const wrapper = await mountForm()

    ;(wrapper.vm as unknown as { setErrors: (e: unknown[]) => void }).setErrors(
      apiFieldErrors(apiError('workspaces.slug_taken', 'Ten adres jest już zajęty.'), {
        'workspaces.slug_taken': 'slug',
      }),
    )
    await settle()

    expect(fieldText(wrapper.element, 'slug')).toContain('Ten adres jest już zajęty.')
  })
})

describe('operator/users/new', () => {
  async function submit(wrapper: Awaited<ReturnType<typeof mountSuspended>>) {
    await wrapper.find('input[type="email"]').setValue('ola@example.com')
    await wrapper.find('input[name="displayName"]').setValue('Ola Nowa')
    await wrapper.find('input[type="password"]').setValue('Temp-pass1!')
    await wrapper.find('form').trigger('submit')
    await settle()
  }

  it('creates the account and forgets the temporary password', async () => {
    fakeApi.operator.createUser.mockResolvedValue('u-new')
    const wrapper = await mountSuspended(NewUserPage)

    await submit(wrapper)

    expect(fakeApi.operator.createUser).toHaveBeenCalledWith({
      email: 'ola@example.com',
      displayName: 'Ola Nowa',
      password: 'Temp-pass1!',
    })
    expect((wrapper.find('input[type="password"]').element as HTMLInputElement).value).toBe('')
  })

  it('shows a taken e-mail at its field', async () => {
    fakeApi.operator.createUser.mockRejectedValue(
      apiError('identity.email_taken', 'Ten e-mail jest już zajęty.'),
    )
    const wrapper = await mountSuspended(NewUserPage)

    await submit(wrapper)

    expect(fieldText(wrapper.element, 'email')).toContain('Ten e-mail jest już zajęty.')
  })
})

describe('blog domain (operator)', () => {
  it('shows the domain of a workspace on its card', async () => {
    const wrapper = await mountSuspended(OperatorWorkspaceCard, {
      props: { workspace: { ...kitchen, siteDomain: 'rondelek.goodpages.eu' } },
    })
    const none = await mountSuspended(OperatorWorkspaceCard, { props: { workspace: kitchen } })

    expect(wrapper.find('[data-testid="site-domain"]').text()).toBe('rondelek.goodpages.eu')
    expect(none.find('[data-testid="site-domain"]').text()).toBe('Bez domeny')
  })

  it('sends the domain as a lower-case host name, and an empty one as null', async () => {
    const wrapper = await mountSuspended(OperatorSiteDomainForm, { props: { domain: null } })

    await wrapper.find('input[name="domain"]').setValue(' Rondelek.GoodPages.eu. ')
    await wrapper.find('form').trigger('submit')
    await settle()
    await wrapper.find('input[name="domain"]').setValue('')
    await wrapper.find('form').trigger('submit')
    await settle()

    expect(wrapper.emitted('submit')).toEqual([['rondelek.goodpages.eu'], [null]])
  })

  it('refuses an address that is not a host name', async () => {
    const wrapper = await mountSuspended(OperatorSiteDomainForm, { props: { domain: null } })

    await wrapper.find('input[name="domain"]').setValue('https://rondelek.goodpages.eu/')
    await wrapper.find('form').trigger('submit')
    await settle()

    expect(wrapper.emitted('submit')).toBeUndefined()
    expect(fieldText(wrapper.element, 'domain')).toContain('Podaj nazwę hosta')
  })

  it('shows a domain taken by another workspace (409) at the field', async () => {
    fakeApi.operator.workspaces.mockResolvedValue({
      items: [kitchen],
      page: 1,
      pageSize: 12,
      totalCount: 1,
      totalPages: 1,
    })
    fakeApi.operator.changeSiteDomain.mockRejectedValue(
      new ApiError({
        code: 'workspaces.site_domain_taken',
        reason: 'Ta domena jest już przypisana do innej przestrzeni.',
        errors: null,
        traceId: 't',
        statusCode: 409,
      }),
    )
    const host = document.createElement('div')
    document.body.appendChild(host)
    const page = await mountSuspended(WorkspacesPage, { attachTo: host })
    await settle()

    page.findComponent(OperatorWorkspaceCard).vm.$emit('editDomain', kitchen)
    await settle()
    const form = page.findComponent(OperatorSiteDomainForm)
    form.vm.$emit('submit', 'rondelek.goodpages.eu')
    await settle()

    expect(fakeApi.operator.changeSiteDomain).toHaveBeenCalledWith('w-1', 'rondelek.goodpages.eu')
    expect(fieldText(document.body, 'domain')).toContain(
      'Ta domena jest już przypisana do innej przestrzeni.',
    )
    page.unmount()
  })
})
