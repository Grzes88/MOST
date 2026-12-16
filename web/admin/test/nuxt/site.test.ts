import { flushPromises } from '@vue/test-utils'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import SitePage from '~~/layers/workspaces/app/pages/[workspace]/site.vue'
import { ApiError } from '~/utils/api/errors'
import type { WorkspaceSite } from '~/utils/api/types'
import { fakeApi, fieldText, permissions, resetFakeApi, usePolish } from './support/fakeApi'

mockNuxtImport('useApi', () => () => fakeApi)

const site = (overrides: Partial<WorkspaceSite> = {}): WorkspaceSite => ({
  displayName: 'Moja Kuchnia',
  tagline: null,
  accentColor: '#C2410C',
  contactEmail: null,
  socialLinks: { youTube: null, instagram: null, facebook: null, tikTok: null, pinterest: null },
  about: null,
  privacyPolicy: null,
  domain: null,
  ...overrides,
})

const settle = async () => {
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}

const mounted: { unmount: () => void }[] = []
afterEach(() => mounted.splice(0).forEach((w) => w.unmount()))

async function mountPage() {
  const host = document.createElement('div')
  document.body.appendChild(host)
  const wrapper = await mountSuspended(SitePage, { route: '/moja-kuchnia/blog', attachTo: host })
  mounted.push(wrapper)
  await settle()
  return wrapper
}

async function openWorkspace(granted = ['Site.View', 'Site.Edit']) {
  resetFakeApi()
  fakeApi.account.permissions.mockResolvedValue(permissions('Owner', granted))
  fakeApi.site.get.mockResolvedValue(site())
  fakeApi.site.update.mockResolvedValue(undefined)
  await usePolish()
  useWorkspaceStore().close()
  await useWorkspaceStore().open('w-1')
  useToast().clear()
  clearNuxtData()
}

const input = (wrapper: Awaited<ReturnType<typeof mountPage>>, name: string) =>
  wrapper.find(`[name="${name}"]`)
const saveButton = (wrapper: Awaited<ReturnType<typeof mountPage>>) =>
  wrapper.findAll('button').find((b) => b.text() === 'Zapisz')

describe('blog settings', () => {
  beforeEach(() => openWorkspace())

  it('shows the defaults, the read-only domain and the hints', async () => {
    const wrapper = await mountPage()

    expect(fakeApi.site.get).toHaveBeenCalledWith('w-1')
    expect(wrapper.find('h1').text()).toBe('Ustawienia bloga')
    expect((input(wrapper, 'displayName').element as HTMLInputElement).value).toBe('Moja Kuchnia')
    expect(fieldText(wrapper.element, 'contactEmail')).toContain('Widoczny na blogu')
    expect(fieldText(wrapper.element, 'domain')).toContain('Ustawia administrator')
    expect((input(wrapper, 'domain').element as HTMLInputElement).readOnly).toBe(true)
    expect(wrapper.find('[data-testid="accent-contrast"]').text()).toBe('Kontrast z białym: 5,1:1')
    expect(wrapper.find('[data-testid="view-blog"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="cheatsheet"]').text()).toContain('**pogrubienie**')
  })

  it('links to the blog when the operator has set a domain', async () => {
    fakeApi.site.get.mockResolvedValue(site({ domain: 'rondelek.goodpages.eu' }))
    const wrapper = await mountPage()

    expect(wrapper.find('[data-testid="view-blog"]').attributes('href')).toBe(
      'https://rondelek.goodpages.eu/',
    )
    expect((input(wrapper, 'domain').element as HTMLInputElement).value).toBe(
      'rondelek.goodpages.eu',
    )
  })

  it('saves the trimmed settings without the domain', async () => {
    fakeApi.site.get.mockResolvedValue(site({ domain: 'rondelek.goodpages.eu' }))
    const wrapper = await mountPage()

    await input(wrapper, 'displayName').setValue('  Rondelek ')
    await input(wrapper, 'accentColor').setValue('#1f5c43')
    await input(wrapper, 'socialLinks.instagram').setValue('https://www.instagram.com/rondelek')
    await wrapper.find('textarea[name="about"]').setValue('**Cześć**\n\nGotuję.')
    await saveButton(wrapper)!.trigger('click')
    await settle()

    expect(fakeApi.site.update).toHaveBeenCalledWith('w-1', {
      displayName: 'Rondelek',
      tagline: null,
      accentColor: '#1F5C43',
      contactEmail: null,
      socialLinks: {
        youTube: null,
        instagram: 'https://www.instagram.com/rondelek',
        facebook: null,
        tikTok: null,
        pinterest: null,
      },
      about: '**Cześć**\n\nGotuję.',
      privacyPolicy: null,
    })
    expect(useToast().toasts.value.map((t) => String(t.title))).toContain(
      'Zapisano ustawienia bloga. Blog odświeży się w ciągu kilku minut.',
    )
  })

  it('does not save a color too light for white text or a link outside the platform', async () => {
    const wrapper = await mountPage()

    await input(wrapper, 'accentColor').setValue('#FFD700')
    await input(wrapper, 'socialLinks.youTube').setValue('https://evil.example.com/youtube.com')
    await saveButton(wrapper)!.trigger('click')
    await settle()

    expect(fakeApi.site.update).not.toHaveBeenCalled()
    expect(fieldText(wrapper.element, 'accentColor')).toContain('Kolor jest za jasny')
    expect(fieldText(wrapper.element, 'socialLinks.youTube')).toContain(
      'Podaj adres https z domeny youtube.com.',
    )
  })

  it('shows the errors of the API at their fields', async () => {
    fakeApi.site.update.mockRejectedValue(
      new ApiError({
        code: 'common.validation_failed',
        reason: 'Popraw zaznaczone pola.',
        errors: { 'socialLinks.Instagram': ['Link musi prowadzić do serwisu.'] },
        traceId: 't',
        statusCode: 400,
      }),
    )
    const wrapper = await mountPage()

    await saveButton(wrapper)!.trigger('click')
    await settle()

    expect(fieldText(wrapper.element, 'socialLinks.instagram')).toContain(
      'Link musi prowadzić do serwisu.',
    )
  })

  it('previews Markdown as elements, with raw HTML as text', async () => {
    fakeApi.site.get.mockResolvedValue(
      site({
        about: '## O mnie\n\n**Cześć** <img src=x onerror=alert(1)> [kliknij](javascript:alert(1))',
      }),
    )
    const wrapper = await mountPage()

    await wrapper
      .findAll('button')
      .find((b) => b.text() === 'Podgląd')!
      .trigger('mousedown')
    await settle()
    const preview = wrapper.find('[data-testid="about-preview"]')

    expect(preview.find('h2').text()).toBe('O mnie')
    expect(preview.find('strong').text()).toBe('Cześć')
    expect(preview.find('img').exists()).toBe(false)
    expect(preview.find('a').exists()).toBe(false)
    expect(preview.text()).toContain('<img src=x onerror=alert(1)>')
  })

  it('lets someone without Site.Edit only read the settings', async () => {
    await openWorkspace(['Site.View'])
    const wrapper = await mountPage()

    expect(wrapper.text()).toContain(
      'Możesz przeglądać ustawienia bloga, ale nie możesz ich zmieniać.',
    )
    expect(saveButton(wrapper)).toBeUndefined()
    expect((input(wrapper, 'displayName').element as HTMLInputElement).disabled).toBe(true)
  })

  it('shows an error when the settings cannot be loaded', async () => {
    fakeApi.site.get.mockRejectedValue(new TypeError('Failed to fetch'))
    const wrapper = await mountPage()

    expect(wrapper.text()).toContain('Nie udało się wczytać ustawień bloga.')
  })
})
