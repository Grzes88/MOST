import { mountSuspended } from '@nuxt/test-utils/runtime'
import { describe, expect, it } from 'vitest'
import AppSidebarBrand from '~/components/app/AppSidebarBrand.vue'
import AppSidebarMenu from '~/components/app/AppSidebarMenu.vue'

const LONG = 'Rondelek — domowe przepisy na co dzień i od święta'

async function brand(collapsed: boolean, props: Record<string, unknown> = {}) {
  return mountSuspended(AppSidebarBrand, {
    props: { name: LONG, subtitle: 'Panel', to: '/rondelek', collapsed, ...props },
  })
}

describe('sidebar brand', () => {
  it('expanded: the letter, the name in one truncated line and "Panel" below', async () => {
    const wrapper = await brand(false)

    const letter = wrapper.find('[data-testid="sidebar-brand-letter"]')
    expect(letter.text()).toBe('R')
    expect(letter.classes()).toEqual(
      expect.arrayContaining(['size-9', 'shrink-0', 'rounded-md', 'bg-operator-accent']),
    )
    const [name, subtitle] = wrapper.findAll('[data-testid="sidebar-brand-text"] > span')
    expect(name!.text()).toBe(LONG)
    expect(name!.classes()).toEqual(expect.arrayContaining(['truncate', 'whitespace-nowrap']))
    expect(subtitle!.text()).toBe('Panel')
    expect(wrapper.find('a').attributes('aria-label')).toBe(LONG)
    expect(wrapper.find('a').attributes('title')).toBeUndefined()
  })

  it('collapsed: the letter only, the full name in title and aria-label', async () => {
    const wrapper = await brand(true)

    expect(wrapper.find('[data-testid="sidebar-brand-text"]').exists()).toBe(false)
    expect(wrapper.text()).toBe('R')
    expect(wrapper.find('a').attributes('title')).toBe(LONG)
    expect(wrapper.find('a').attributes('aria-label')).toBe(LONG)
  })

  it('keeps the square in the same place in both states', async () => {
    const expanded = await brand(false)
    const collapsed = await brand(true)

    // Same link layout and the same first child: nothing moves when the text goes away.
    expect(collapsed.find('a').classes()).toEqual(expanded.find('a').classes())
    expect(collapsed.find('a > span').attributes('data-testid')).toBe('sidebar-brand-letter')
    expect(collapsed.find('[data-testid="sidebar-brand-letter"]').classes()).toEqual(
      expanded.find('[data-testid="sidebar-brand-letter"]').classes(),
    )
  })

  it('takes a given letter (Operator Center: "M")', async () => {
    const wrapper = await brand(false, {
      name: 'Centrum operatora',
      subtitle: undefined,
      letter: 'M',
    })

    expect(wrapper.find('[data-testid="sidebar-brand-letter"]').text()).toBe('M')
    expect(wrapper.findAll('[data-testid="sidebar-brand-text"] > span')).toHaveLength(1)
  })

  it('centres the menu icons under the square when the sidebar is collapsed', async () => {
    const sections = [
      { heading: null, items: [{ label: 'Przegląd', icon: 'i-lucide-house', to: '/x' }] },
    ]
    const collapsed = await mountSuspended(AppSidebarMenu, {
      props: { sections, label: 'Menu', collapsed: true },
    })
    const expanded = await mountSuspended(AppSidebarMenu, {
      props: { sections, label: 'Menu', collapsed: false },
    })

    expect(collapsed.find('a').classes()).toEqual(
      expect.arrayContaining(['justify-center', 'px-0']),
    )
    expect(expanded.find('a').classes()).not.toContain('justify-center')
  })
})
