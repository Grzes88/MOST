import { flushPromises } from '@vue/test-utils'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { UApp } from '#components'
import DefaultLayout from '~/layouts/default.vue'
import OperatorLayout from '~/layouts/operator.vue'
import type { MostNavigationItem } from '~/app.config'
import ForbiddenPage from '~/pages/forbidden.vue'
import AppTopBar from '~/components/app/AppTopBar.vue'
import AppLanguageSwitcher from '~/components/app/AppLanguageSwitcher.vue'
import OverviewPage from '~~/layers/workspaces/app/pages/[workspace]/index.vue'
import { anna, fakeApi, operator, permissions, resetFakeApi, usePolish } from './support/fakeApi'

mockNuxtImport('useApi', () => () => fakeApi)

const settle = async () => {
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}

async function signedInAs(me = anna, granted = ['Members.View']) {
  resetFakeApi(me)
  fakeApi.account.permissions.mockResolvedValue(permissions('Owner', granted))
  await usePolish()
  const session = useSessionStore()
  await session.loadMe()
  fakeApi.operator.workspaceBySlug.mockResolvedValue({ id: 'w-1', slug: 'moja-kuchnia' })
  useWorkspaceStore().close()
  await useWorkspaceStore().open('w-1')
}

describe('navigation from the layers', () => {
  it('has a label in both languages for every menu entry and section', async () => {
    const i18n = useNuxtApp().$i18n
    const items = Object.values(useAppConfig().most?.navigation ?? {}) as MostNavigationItem[]
    const keys = items.flatMap((item) =>
      [item.label, item.description, item.section].filter((key): key is string => !!key),
    )

    expect(items.length).toBeGreaterThanOrEqual(4)
    for (const locale of ['pl', 'en'] as const) {
      for (const key of keys) {
        expect(i18n.te(key, locale), `${key} (${locale})`).toBe(true)
      }
    }
  })

  it('merges the menus of all layers and filters them by permission', async () => {
    await signedInAs(anna, [])
    const Probe = defineComponent({
      setup() {
        const workspace = useNavigation('workspace')
        const operatorMenu = useNavigation('operator')
        return () =>
          h('div', [
            h('p', { id: 'workspace' }, workspace.items.value.map((i) => i.label).join('|')),
            h(
              'p',
              { id: 'operator' },
              operatorMenu.sections.value.map((s) => `${s.heading}:${s.items.length}`).join('|'),
            ),
          ])
      },
    })

    const withoutMembers = await mountSuspended(Probe, { route: '/moja-kuchnia' })
    expect(withoutMembers.find('#workspace').text()).toBe('Przegląd')
    expect(withoutMembers.find('#operator').text()).toBe('null:1|operator.nav.administration:1')

    fakeApi.account.permissions.mockResolvedValue(permissions('Owner', ['Members.View']))
    await useWorkspaceStore().reload()
    await settle()
    expect(withoutMembers.find('#workspace').text()).toBe('Przegląd|Członkowie')
  })
})

describe('top bar', () => {
  it('shows the role of the member and the switcher', async () => {
    await signedInAs(anna)
    const wrapper = await mountSuspended(AppTopBar, { route: '/moja-kuchnia' })

    expect(wrapper.text()).toContain('Przestrzeń')
    expect(wrapper.text()).toContain('Ty · Właściciel')
  })

  it('shows "You · Operator" for the operator', async () => {
    await signedInAs(operator)
    const wrapper = await mountSuspended(AppTopBar, { route: '/operator/przestrzenie' })

    expect(wrapper.text()).toContain('Ty · Operator')
  })

  it('names the client workspace the operator entered without being its member', async () => {
    await signedInAs({ ...operator, workspaces: [] })
    const wrapper = await mountSuspended(AppTopBar, { route: '/moja-kuchnia' })

    expect(wrapper.text()).toContain('Moja Kuchnia')
    expect(wrapper.text()).not.toContain('w-1')
  })

  it('keeps the open workspace in the switcher on account pages', async () => {
    await signedInAs(anna)
    const wrapper = await mountSuspended(AppTopBar, { route: '/konto/haslo' })

    expect(wrapper.text()).toContain('Moja Kuchnia')
  })
})

describe('workspace overview', () => {
  beforeEach(() => signedInAs(anna))

  it('shows shortcuts to the available modules', async () => {
    const wrapper = await mountSuspended(OverviewPage, { route: '/moja-kuchnia' })

    expect(wrapper.find('h1').text()).toBe('Przegląd')
    expect(wrapper.text()).toContain('Twoja rola: Właściciel.')
    expect(wrapper.find('a[href="/moja-kuchnia/zespol"]').exists()).toBe(true)
    // Without Content.View neither the recipes card nor the menu entry is there.
    expect(wrapper.text()).not.toContain('Wszystkie przepisy')
  })

  it('shows the cards of the layers (most.overview) the user may see', async () => {
    await signedInAs(anna, ['Members.View', 'Content.View'])
    const page = (items: unknown[], totalCount: number) => ({
      items,
      page: 1,
      pageSize: 1,
      totalCount,
      totalPages: totalCount,
    })
    fakeApi.recipes.list.mockImplementation((_: string, filter: { status?: string }) =>
      Promise.resolve(
        filter.status === 'Draft'
          ? page([], 3)
          : filter.status === 'Scheduled'
            ? page(
                [
                  {
                    id: 'r-9',
                    slug: 'pierniki',
                    title: 'Pierniki',
                    publishedAt: '2026-12-20T08:00:00Z',
                  },
                ],
                1,
              )
            : page([], 12),
      ),
    )
    clearNuxtData()

    const wrapper = await mountSuspended(OverviewPage, { route: '/moja-kuchnia' })
    await settle()

    expect(fakeApi.recipes.list).toHaveBeenCalledWith('w-1', {
      status: 'Scheduled',
      sort: 'publishedAt',
      pageSize: 1,
    })
    expect(wrapper.text()).toContain('Wszystkie przepisy')
    expect(wrapper.text()).toContain('12')
    expect(wrapper.text()).toContain('Szkice')
    expect(wrapper.find('a[href="/moja-kuchnia/przepisy/pierniki"]').text()).toBe('Pierniki')
    expect(wrapper.find('a[href="/moja-kuchnia/przepisy"]').exists()).toBe(true)
  })
})

describe('language switcher', () => {
  it('switches the language and saves it on the account', async () => {
    await signedInAs(anna)
    fakeApi.account.savePreferredLanguage.mockResolvedValue(undefined)
    const Probe = defineComponent({
      setup(_, { expose }) {
        expose(useLocaleSwitch())
        return () => h(AppLanguageSwitcher)
      },
    })
    const wrapper = await mountSuspended(Probe)

    await (wrapper.vm as unknown as ReturnType<typeof useLocaleSwitch>).change('en')
    await settle()

    expect(useNuxtApp().$i18n.locale.value).toBe('en')
    expect(localStorage.getItem('most.locale')).toBe('en')
    expect(fakeApi.account.savePreferredLanguage).toHaveBeenCalledWith('en')
    wrapper.unmount()
    await usePolish()
  })
})

describe('forbidden page', () => {
  it('explains and links back to the start', async () => {
    await usePolish()
    const wrapper = await mountSuspended(ForbiddenPage)

    expect(wrapper.text()).toContain('Nie masz dostępu do tej strony.')
    expect(wrapper.find('a[href="/"]').exists()).toBe(true)
  })
})

/*
 * Menu below lg (004c). happy-dom does not evaluate media queries, so the tests check the classes that show the
 * menu button below lg and the sidebar from lg, and drive the drawer itself; the screenshots show the result.
 */
describe('menu drawer', () => {
  const mounted: { unmount: () => void }[] = []
  // The language test above leaves English chosen in this browser.
  beforeEach(() => localStorage.removeItem('most.locale'))
  /** Signed in, then Polish again: the language test above saved English in the profile of the fake API. */
  async function signedInPolish(me = anna) {
    await signedInAs(me)
    await usePolish()
  }
  afterEach(() => {
    while (mounted.length > 0) mounted.pop()!.unmount()
  })

  async function mountLayout(layout: typeof DefaultLayout, route: string) {
    const Shell = defineComponent({
      setup: () => () =>
        h(UApp, null, { default: () => h(layout, null, { default: () => h('p', 'page') }) }),
    })
    const host = document.createElement('div')
    document.body.appendChild(host)
    const wrapper = await mountSuspended(Shell, { route, attachTo: host })
    mounted.push(wrapper)
    await settle()
    // The router is shared between tests (an earlier test may have navigated away): a route change that lands
    // later would close a drawer opened in the meantime, so start only once the router is on this route.
    await vi.waitFor(() => expect(useRouter().currentRoute.value.path).toBe(route), {
      timeout: 4000,
      interval: 20,
    })
    return wrapper
  }

  const drawer = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const toggle = (wrapper: Awaited<ReturnType<typeof mountLayout>>) =>
    wrapper.find('[data-testid="menu-toggle"]')

  it('shows the menu button below lg and the sidebar with the collapse button from lg', async () => {
    await signedInPolish()
    const wrapper = await mountLayout(DefaultLayout, '/moja-kuchnia')

    expect(toggle(wrapper).classes()).toContain('lg:hidden')
    expect(toggle(wrapper).attributes('aria-label')).toBe('Otwórz pasek boczny')
    expect(toggle(wrapper).attributes('aria-expanded')).toBe('false')
    // The collapse button was hidden at every width ("hidden lg:flex" + "lg:hidden"); now it is there from lg.
    const collapse = wrapper.find('[data-testid="sidebar-collapse"]')
    expect(collapse.classes()).toEqual(expect.arrayContaining(['hidden', 'lg:flex']))
    expect(collapse.classes()).not.toContain('lg:hidden')
    const sidebar = wrapper.find('[data-slot="root"][data-collapsed]')
    expect(sidebar.classes()).toEqual(expect.arrayContaining(['hidden', 'lg:flex']))
    expect(sidebar.text()).toContain('Członkowie')
    expect(drawer()).toBeNull()
  })

  /*
   * The drawer opens and closes asynchronously (lazily loaded slideover, portal, transition), and choosing an
   * entry navigates (lazy page, middleware): the tests wait for the state, never for a fixed time.
   */
  const waitFor = <T>(check: () => T) => vi.waitFor(check, { timeout: 4000, interval: 20 })

  /** Opens the drawer and waits until the given menu link is rendered inside it (the menu fills in after the dialog). */
  async function openDrawer(
    wrapper: Awaited<ReturnType<typeof mountLayout>>,
    href: string,
  ): Promise<HTMLAnchorElement> {
    await waitFor(() => expect(drawer()).toBeNull())
    await toggle(wrapper).trigger('click')
    return waitFor(() => {
      const link = drawer()?.querySelector<HTMLAnchorElement>(`nav a[href="${href}"]`)
      expect(link).toBeTruthy()
      return link!
    })
  }

  it('opens the workspace menu as a drawer and closes it after choosing an entry', async () => {
    await signedInPolish()
    const wrapper = await mountLayout(DefaultLayout, '/moja-kuchnia')

    const link = await openDrawer(wrapper, '/moja-kuchnia/zespol')
    expect(drawer()?.textContent).toContain('Moja Kuchnia')
    expect(link.textContent).toContain('Członkowie')
    await waitFor(() => expect(toggle(wrapper).attributes('aria-expanded')).toBe('true'))

    link.click()

    await waitFor(() => expect(useRouter().currentRoute.value.path).toBe('/moja-kuchnia/zespol'))
    await waitFor(() => expect(drawer()).toBeNull())
    await waitFor(() => expect(toggle(wrapper).attributes('aria-expanded')).toBe('false'))
  })

  it('closes the drawer with Escape', async () => {
    await signedInPolish()
    const wrapper = await mountLayout(DefaultLayout, '/moja-kuchnia')

    await openDrawer(wrapper, '/moja-kuchnia/zespol')
    drawer()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))

    await waitFor(() => expect(drawer()).toBeNull())
    expect(useRouter().currentRoute.value.path).toBe('/moja-kuchnia')
  })

  it('closes the drawer with a click next to it', async () => {
    await signedInPolish()
    const wrapper = await mountLayout(DefaultLayout, '/moja-kuchnia')

    await openDrawer(wrapper, '/moja-kuchnia/zespol')
    // The dimmed overlay next to the drawer (outside the dialog content).
    const overlay = await waitFor(() => {
      const element = document.body.querySelector<HTMLElement>('[data-slot="overlay"]')
      expect(element).toBeTruthy()
      return element!
    })
    // Reka starts listening for clicks outside on the next task after the drawer mounts, so the click is
    // repeated until the drawer is gone (a click on a closing drawer does nothing).
    await waitFor(() => {
      if (overlay.isConnected) {
        overlay.dispatchEvent(
          new PointerEvent('pointerdown', { bubbles: true, pointerType: 'mouse' }),
        )
        overlay.dispatchEvent(
          new PointerEvent('pointerup', { bubbles: true, pointerType: 'mouse' }),
        )
        overlay.click()
      }
      expect(drawer()).toBeNull()
    })
    expect(useRouter().currentRoute.value.path).toBe('/moja-kuchnia')
  })

  it('shows the letter square and the workspace name at the top of the sidebar and of the drawer', async () => {
    await signedInPolish()
    const wrapper = await mountLayout(DefaultLayout, '/moja-kuchnia')

    const brand = wrapper.find('[data-slot="root"] [data-testid="sidebar-brand"]')
    expect(brand.attributes('href')).toBe('/moja-kuchnia')
    expect(brand.find('[data-testid="sidebar-brand-letter"]').text()).toBe('M')
    expect(brand.find('[data-testid="sidebar-brand-text"]').text()).toContain('Moja Kuchnia')
    expect(brand.find('[data-testid="sidebar-brand-text"]').text()).toContain('Panel')

    await openDrawer(wrapper, '/moja-kuchnia/zespol')
    const inDrawer = drawer()?.querySelector('[data-testid="sidebar-brand"]')
    expect(
      inDrawer?.querySelector('[data-testid="sidebar-brand-letter"]')?.textContent?.trim(),
    ).toBe('M')
    expect(inDrawer?.textContent).toContain('Moja Kuchnia')
  })

  it('opens the Operator Center menu as a drawer too', async () => {
    await signedInPolish(operator)
    const wrapper = await mountLayout(OperatorLayout, '/operator/przestrzenie')

    expect(toggle(wrapper).classes()).toContain('lg:hidden')
    const users = await openDrawer(wrapper, '/operator/uzytkownicy')

    expect(drawer()?.textContent).toContain('Centrum operatora')
    expect(users.textContent).toContain('Użytkownicy')
    expect(drawer()?.querySelector('nav a[href="/operator/przestrzenie"]')?.textContent).toContain(
      'Klienci',
    )
  })
})
