import { flushPromises } from '@vue/test-utils'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { beforeEach, describe, expect, it } from 'vitest'
import MembersPage from '~~/layers/workspaces/app/pages/[workspace]/members.vue'
import MemberAddForm from '~~/layers/workspaces/app/components/member/MemberAddForm.vue'
import MemberTable from '~~/layers/workspaces/app/components/member/MemberTable.vue'
import { ApiError } from '~/utils/api/errors'
import type { Member } from '~/utils/api/types'
import { fakeApi, fieldText, permissions, resetFakeApi, usePolish } from './support/fakeApi'

mockNuxtImport('useApi', () => () => fakeApi)

const members: Member[] = [
  {
    id: 'm-1',
    userId: 'u-anna',
    email: 'anna@example.com',
    displayName: 'Anna Nowak',
    role: 'Owner',
    requiresPublishApproval: false,
    createdAt: '2026-11-01T10:00:00Z',
  },
  {
    id: 'm-2',
    userId: 'u-jan',
    email: 'jan@example.com',
    displayName: 'Jan Kowalski',
    role: 'Editor',
    requiresPublishApproval: true,
    createdAt: '2026-11-02T10:00:00Z',
  },
]

const settle = async () => {
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}

describe('members page', () => {
  beforeEach(async () => {
    resetFakeApi()
    fakeApi.members.list.mockResolvedValue({
      items: members,
      page: 1,
      pageSize: 50,
      totalCount: 2,
      totalPages: 1,
    })
    await usePolish()
    useWorkspaceStore().close()
    await useWorkspaceStore().open('w-1')
    clearNuxtData()
  })

  it('lists the members with their roles and the Polish count', async () => {
    const wrapper = await mountSuspended(MembersPage, { route: '/moja-kuchnia/zespol' })
    await settle()

    expect(fakeApi.members.list).toHaveBeenCalledWith('w-1')
    expect(wrapper.text()).toContain('2 członków')
    expect(wrapper.text()).toContain('Anna Nowak')
    expect(wrapper.text()).toContain('jan@example.com')
  })

  it('shows an error when the list cannot be loaded', async () => {
    fakeApi.members.list.mockRejectedValue(new TypeError('Failed to fetch'))
    const wrapper = await mountSuspended(MembersPage, { route: '/moja-kuchnia/zespol' })
    await settle()

    expect(wrapper.text()).toContain('Nie udało się wczytać członków.')
  })
})

describe('MemberTable', () => {
  beforeEach(() => usePolish())

  it('lets an editor change only non-owners and asks the page to change a role', async () => {
    const wrapper = await mountSuspended(MemberTable, {
      props: {
        members,
        assignableRoles: ['Editor', 'Viewer'],
        canTouchOwners: false,
        canEdit: true,
        canDelete: true,
      },
    })

    // The owner's row: a role pill and no remove button; Jan's row: a role select and a remove button.
    expect(wrapper.findAll('button').filter((b) => b.text() === 'Usuń')).toHaveLength(1)
    expect(wrapper.text()).toContain('Właściciel')

    const table = wrapper.findComponent({ name: 'MemberRoleSelect' })
    table.vm.$emit('update:modelValue', 'Viewer')
    await settle()

    expect(wrapper.emitted('changeRole')?.[0]).toEqual([members[1], 'Viewer'])
  })
})

describe('MemberAddForm', () => {
  beforeEach(() => usePolish())

  it('sends the e-mail and the role', async () => {
    const wrapper = await mountSuspended(MemberAddForm, { props: { roles: ['Editor', 'Viewer'] } })

    await wrapper.find('input[type="email"]').setValue('ola@example.com')
    await wrapper.find('form').trigger('submit')
    await settle()

    expect(wrapper.emitted('submit')?.[0]).toEqual([{ email: 'ola@example.com', role: 'Viewer' }])
  })

  it('shows an API error at the e-mail field', async () => {
    const wrapper = await mountSuspended(MemberAddForm, { props: { roles: ['Editor', 'Viewer'] } })

    ;(wrapper.vm as unknown as { setErrors: (e: unknown[]) => void }).setErrors(
      apiFieldErrors(
        new ApiError({
          code: 'workspaces.already_member',
          reason: 'Ta osoba jest już członkiem przestrzeni.',
          errors: null,
          traceId: 't',
          statusCode: 409,
        }),
        { 'workspaces.already_member': 'email' },
      ),
    )
    await settle()

    expect(fieldText(wrapper.element, 'email')).toContain(
      'Ta osoba jest już członkiem przestrzeni.',
    )
  })
})

describe('members page with view permission only', () => {
  beforeEach(async () => {
    resetFakeApi()
    fakeApi.account.permissions.mockResolvedValue(permissions('Viewer', ['Members.View']))
    fakeApi.members.list.mockResolvedValue({
      items: members,
      page: 1,
      pageSize: 50,
      totalCount: 2,
      totalPages: 1,
    })
    await usePolish()
    useWorkspaceStore().close()
    await useWorkspaceStore().open('w-1')
    clearNuxtData()
  })

  it('hides adding, role changes and removing', async () => {
    const wrapper = await mountSuspended(MembersPage, { route: '/moja-kuchnia/zespol' })
    await settle()

    expect(wrapper.text()).not.toContain('Dodaj członka')
    expect(wrapper.findAll('button').filter((b) => b.text() === 'Usuń')).toHaveLength(0)
  })
})

describe('MemberTable on a phone and the only owner', () => {
  beforeEach(() => usePolish())

  const props = (list: Member[]) => ({
    members: list,
    assignableRoles: ['Owner', 'Editor', 'Viewer'] as const,
    canTouchOwners: true,
    canEdit: true,
    canDelete: true,
  })
  const removeButtons = (wrapper: { findAll: (s: string) => { text: () => string }[] }) =>
    wrapper.findAll('button').filter((b) => b.text() === 'Usuń')

  it('renders cards below md and the table from md', async () => {
    const wrapper = await mountSuspended(MemberTable, { props: props(members) })

    // happy-dom does not evaluate media queries: the breakpoint classes switch the two views.
    expect(wrapper.find('[data-testid="member-table"]').classes()).toEqual(
      expect.arrayContaining(['hidden', 'md:block']),
    )
    const cards = wrapper.find('[data-testid="member-cards"]')
    expect(cards.classes()).toContain('md:hidden')
    const items = cards.findAll('[data-testid="member-card"]')
    expect(items).toHaveLength(2)
    expect(items[1]!.text()).toContain('jan@example.com')
    expect(items[1]!.text()).toContain('Wymaga akceptacji publikacji')
    // Removing is in the "⋯" menu of the card (44 × 44 px).
    expect(items[1]!.find('button[aria-label="Akcje: Jan Kowalski"]').classes()).toContain(
      'size-11',
    )
  })

  it('does not offer to remove the only owner', async () => {
    const wrapper = await mountSuspended(MemberTable, { props: props(members) })

    // Jan only: Anna is the only owner (table and no "⋯" on her card).
    expect(removeButtons(wrapper)).toHaveLength(1)
    expect(wrapper.find('button[aria-label="Akcje: Anna Nowak"]').exists()).toBe(false)
  })

  it('offers to remove an owner when there is another one', async () => {
    const twoOwners = [members[0]!, { ...members[1]!, role: 'Owner' as const }]
    const wrapper = await mountSuspended(MemberTable, { props: props(twoOwners) })

    expect(removeButtons(wrapper)).toHaveLength(2)
    expect(wrapper.find('button[aria-label="Akcje: Anna Nowak"]').exists()).toBe(true)
  })
})
