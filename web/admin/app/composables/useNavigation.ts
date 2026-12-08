import type { NavigationMenuItem } from '@nuxt/ui'
import { resolveMostPath, routeParamNames } from '../../../shared/routes/map'
import type { MostNavigationItem } from '~/app.config'

export interface NavigationSection {
  /** i18n key of the heading; null for the group without a heading. */
  heading: string | null
  items: NavigationMenuItem[]
}

/** Menu entries of all layers for one menu, filtered by permission, sorted, with translated labels. */
export function useNavigation(menu: MostNavigationItem['menu']) {
  const appConfig = useAppConfig()
  const workspace = useWorkspaceStore()
  const { t } = useI18n()

  const entries = computed(() =>
    Object.values((appConfig.most?.navigation ?? {}) as Record<string, MostNavigationItem>)
      .filter((item) => item.menu === menu)
      .filter(
        (item) => !item.permission || workspace.can(item.permission.area, item.permission.action),
      )
      // A workspace entry needs an open workspace (its slug is in the address).
      .filter(
        (item) =>
          !routeParamNames(item.route).includes('workspace') ||
          Boolean(workspace.current?.workspaceSlug),
      )
      .sort((a, b) => a.order - b.order),
  )

  const toItem = (item: MostNavigationItem): NavigationMenuItem => {
    const slug = workspace.current?.workspaceSlug
    return {
      // Labels are i18n keys declared by the layers (checked by check:locales and the tests).
      // eslint-disable-next-line @intlify/vue-i18n/no-dynamic-keys
      label: t(item.label),
      // eslint-disable-next-line @intlify/vue-i18n/no-dynamic-keys
      description: item.description ? t(item.description) : undefined,
      icon: item.icon,
      to: resolveMostPath(item.route, slug ? { workspace: slug } : {}),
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
