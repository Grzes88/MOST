// Nuxt module: gives every page the path of its name in the route map (map.ts). Pages keep English file names and
// declare only `definePageMeta({ name: '<route name>' })`; the Polish address is written here, in `pages:resolved`
// (after Nuxt has read the names from definePageMeta). Anything that does not fit the map fails the build.
// No imports from Nuxt: this layer has no node_modules of its own, so the types below describe what is used.
import { routeGroups, type MostRouteGroup } from './map'

/** The part of Nuxt's page (NuxtPage) this module reads and writes. */
export interface RoutePage {
  name?: string
  path: string
  file?: string
  alias?: string | string[]
  children?: RoutePage[]
}

export interface RouteMapOptions {
  /** The routes of this app. */
  group: MostRouteGroup
  /** One page that answers the old addresses of the app (redirects); its first path is the route, the rest aliases. */
  legacy?: { name: string; paths: readonly string[] }
}

/**
 * Sets the path of every page from the map. A child of a nested route gets its path relative to the parent; the
 * child's full path must start with the parent's. A parent without a name of its own (a layout route such as
 * `[workspace].vue`) takes the path of its index child. Every route of the group must have exactly one page.
 */
export function applyRouteMap(pages: RoutePage[], options: RouteMapOptions): void {
  const routes: Record<string, string> = routeGroups[options.group]
  const used = new Set<string>()

  const fail = (page: RoutePage, problem: string): never => {
    throw new Error(`[most-routes] ${page.file ?? page.name ?? page.path}: ${problem}`)
  }

  const fullPathOf = (page: RoutePage): string => {
    if (page.name !== undefined && page.name in routes) {
      return routes[page.name] as string
    }
    const index = page.children?.find((child) => child.path === '')
    if (page.children?.length) {
      if (!index) {
        return fail(page, 'a parent route without a name needs an index child.')
      }
      return fullPathOf(index)
    }
    return fail(
      page,
      `the route name "${page.name ?? ''}" is not in the "${options.group}" route map ` +
        `(definePageMeta({ name }) with a name from web/shared/routes/map.ts).`,
    )
  }

  const visit = (list: RoutePage[], parentPath: string | null): void => {
    for (const page of list) {
      if (options.legacy && page.name === options.legacy.name) {
        if (parentPath !== null) fail(page, 'the legacy page must be a top-level page.')
        const [path, ...aliases] = options.legacy.paths
        if (!path) fail(page, 'the legacy page needs at least one path.')
        page.path = path as string
        page.alias = aliases
        continue
      }

      // Read the children's paths before this page's path changes.
      const full = fullPathOf(page)
      const named = page.name !== undefined && page.name in routes
      if (named) {
        if (used.has(page.name as string)) fail(page, `the route "${page.name}" has two pages.`)
        used.add(page.name as string)
      }

      if (parentPath === null) {
        page.path = full
      } else if (full === parentPath) {
        page.path = ''
      } else if (full.startsWith(parentPath === '/' ? '/' : `${parentPath}/`)) {
        page.path = full.slice(parentPath === '/' ? 1 : parentPath.length + 1)
      } else {
        fail(
          page,
          `the path "${full}" does not start with the path of its parent route "${parentPath}".`,
        )
      }

      if (page.children?.length) {
        visit(page.children, full)
      }
    }
  }

  visit(pages, null)

  const missing = Object.keys(routes).filter((name) => !used.has(name))
  if (missing.length > 0) {
    throw new Error(`[most-routes] routes without a page: ${missing.join(', ')}.`)
  }
}

interface NuxtLike {
  hook: (name: 'pages:resolved', callback: (pages: RoutePage[]) => void) => void
}

/** `modules: [[mostRoutesModule, { group: 'panel' }]]` in the app's nuxt.config.ts. */
export default function mostRoutesModule(options: Partial<RouteMapOptions>, nuxt: NuxtLike): void {
  const { group } = options
  if (!group) {
    throw new Error(
      '[most-routes] the module needs the route group of the app ({ group: "panel" }).',
    )
  }
  nuxt.hook('pages:resolved', (pages) => applyRouteMap(pages, { ...options, group }))
}
