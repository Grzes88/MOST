import type { NavigationMenuItem } from '@nuxt/ui'
import type { MostNavigationItem } from '~/app.config'

export interface NavigationSection {
  /** i18n key of the heading; null for the group without a heading. */
  heading: string | null
  items: NavigationMenuItem[]
}

/** Menu entries of all layers for one menu, filtered by permission, sorted, with translated labels. */
export function useNavigation(menu: MostNavigationItem['menu']) {
  const appConfig = useAppConfig()
  const route = useRoute()
  const workspace = useWorkspaceStore()
  const { t } = useI18n()

  const entries = computed(() =>
    Object.values((appConfig.most?.navigation ?? {}) as Record<string, MostNavigationItem>)
      .filter((item) => item.menu === menu)
      .filter(
        (item) => !item.permission || workspace.can(item.permission.area, item.permission.action),
      )
      .sort((a, b) => a.order - b.order),
  )

  const toItem = (item: MostNavigationItem): NavigationMenuItem => {
    const workspaceId = typeof route.params.workspaceId === 'string' ? route.params.workspaceId : ''
    return {
      // Labels are i18n keys declared by the layers (checked by check:locales and the tests).
      // eslint-disable-next-line @intlify/vue-i18n/no-dynamic-keys
      label: t(item.label),
      // eslint-disable-next-line @intlify/vue-i18n/no-dynamic-keys
      description: item.description ? t(item.description) : undefined,
      icon: item.icon,
      to: item.to.replace(':workspaceId', workspaceId),
      exact: item.exact ?? false,
    }
  }

  const sections = computed<NavigationSection[]>(() => {
    const result: NavigationSection[] = []
    for (const item of entries.value) {
      const heading = item.section ?? null
      let section = result.find((s) => s.heading === heading)
      if (!section) {
        section = { heading, items: [] }
        result.push(section)
      }
      section.items.push(toItem(item))
    }
    return result
  })

  const items = computed(() => sections.value.flatMap((section) => section.items))

  return { sections, items }
}
