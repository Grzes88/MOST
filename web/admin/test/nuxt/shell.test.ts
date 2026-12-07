import { flushPromises } from '@vue/test-utils'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { defineComponent, h } from 'vue'
import { UApp } from '#components'
import DefaultLayout from '~/layouts/default.vue'
import OperatorLayout from '~/layouts/operator.vue'
import type { MostNavigationItem } from '~/app.config'
import ForbiddenPage from '~/pages/forbidden.vue'
import AppTopBar from '~/components/app/AppTopBar.vue'
import AppLanguageSwitcher from '~/components/app/AppLanguageSwitcher.vue'
import OverviewPage from '~~/layers/workspaces/app/pages/w/[workspaceId]/index.vue'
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

    const withoutMembers = await mountSuspended(Probe, { route: '/w/w-1' })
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
    const wrapper = await mountSuspended(AppTopBar, { route: '/w/w-1' })

    expect(wrapper.text()).toContain('Przestrzeń')
    expect(wrapper.text()).toContain('Ty · Właściciel')
  })

  it('shows "You · Operator" for the operator', async () => {
    await signedInAs(operator)
    const wrapper = await mountSuspended(AppTopBar, { route: '/operator/workspaces' })

    expect(wrapper.text()).toContain('Ty · Operator')
  })

  it('names the client workspace the operator entered without being its member', async () => {
    await signedInAs({ ...operator, workspaces: [] })
    const wrapper = await mountSuspended(AppTopBar, { route: '/w/w-1' })

    expect(wrapper.text()).toContain('Moja Kuchnia')
    expect(wrapper.text()).not.toContain('w-1')
  })

  it('keeps the open workspace in the switcher on account pages', async () => {
    await signedInAs(anna)
    const wrapper = await mountSuspended(AppTopBar, { route: '/account/password' })

    expect(wrapper.text()).toContain('Moja Kuchnia')
  })
})

describe('workspace overview', () => {
  beforeEach(() => signedInAs(anna))

  it('shows shortcuts to the available modules', async () => {
    const wrapper = await mountSuspended(OverviewPage, { route: '/w/w-1' })

    expect(wrapper.find('h1').text()).toBe('Przegląd')
    expect(wrapper.text()).toContain('Twoja rola: Właściciel.')
    expect(wrapper.find('a[href="/w/w-1/members"]').exists()).toBe(true)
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
            ? page([{ id: 'r-9', title: 'Pierniki', publishedAt: '2026-12-20T08:00:00Z' }], 1)
            : page([], 12),
      ),
    )
    clearNuxtData()

    const wrapper = await mountSuspended(OverviewPage, { route: '/w/w-1' })
    await settle()

    expect(fakeApi.recipes.list).toHaveBeenCalledWith('w-1', {
      status: 'Scheduled',
      sort: 'publishedAt',
      pageSize: 1,
    })
    expect(wrapper.text()).toContain('Wszystkie przepisy')
    expect(wrapper.text()).toContain('12')
    expect(wrapper.text()).toContain('Szkice')
    expect(wrapper.find('a[href="/w/w-1/recipes/r-9"]').text()).toBe('Pierniki')
    expect(wrapper.find('a[href="/w/w-1/recipes"]').exists()).toBe(true)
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
  /** Lets the router finish a navigation (lazy page component, middleware) and the drawer close. */
  const navigated = async () => {
    await new Promise((resolve) => setTimeout(resolve, 200))
    await settle()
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
    return wrapper
  }

  const drawer = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
  const toggle = (wrapper: Awaited<ReturnType<typeof mountLayout>>) =>
    wrapper.find('[data-testid="menu-toggle"]')

  it('shows the menu button below lg and the sidebar with the collapse button from lg', async () => {
    await signedInPolish()
    const wrapper = await mountLayout(DefaultLayout, '/w/w-1')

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

  it('opens the workspace menu as a drawer and closes it after choosing an entry', async () => {
    await signedInPolish()
    const wrapper = await mountLayout(DefaultLayout, '/w/w-1')

    await toggle(wrapper).trigger('click')
    await settle()

    const opened = drawer()!
    expect(opened).not.toBeNull()
    expect(opened.textContent).toContain('Moja Kuchnia')
    const link = opened.querySelector<HTMLAnchorElement>('a[href="/w/w-1/members"]')!
    expect(link.textContent).toContain('Członkowie')
    expect(toggle(wrapper).attributes('aria-expanded')).toBe('true')

    link.click()
    await navigated()

    expect(useRouter().currentRoute.value.path).toBe('/w/w-1/members')
    expect(drawer()).toBeNull()
    expect(toggle(wrapper).attributes('aria-expanded')).toBe('false')
  })

  it('closes the drawer with Escape', async () => {
    await signedInPolish()
    const wrapper = await mountLayout(DefaultLayout, '/w/w-1')

    await toggle(wrapper).trigger('click')
    await settle()
    drawer()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    await settle()

    expect(drawer()).toBeNull()
  })

  it('opens the Operator Center menu as a drawer too', async () => {
    await signedInPolish(operator)
    const wrapper = await mountLayout(OperatorLayout, '/operator/workspaces')

    expect(toggle(wrapper).classes()).toContain('lg:hidden')
    await toggle(wrapper).trigger('click')
    await navigated()

    const opened = drawer()!
    expect(opened.textContent).toContain('Centrum')
    expect(opened.querySelector('nav a[href="/operator/workspaces"]')?.textContent).toContain(
      'Klienci',
    )
    expect(opened.querySelector('nav a[href="/operator/users"]')?.textContent).toContain(
      'Użytkownicy',
    )
  })
})
