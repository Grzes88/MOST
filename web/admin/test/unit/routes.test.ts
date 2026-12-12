import { readFileSync } from 'node:fs'
import { describe, expect, expectTypeOf, it } from 'vitest'
import {
  blogRoutes,
  mostPath,
  mostRoutes,
  panelRoutes,
  resolveMostPath,
  routeGroups,
  routeParamNames,
  type MostRouteName,
} from '../../../shared/routes/map'
import { applyRouteMap, type RoutePage } from '../../../shared/routes/module'
import { legacyPaths } from '~/utils/legacyRoutes'

const names = Object.keys(mostRoutes) as MostRouteName[]

describe('route map', () => {
  it('resolves every route name, with its parameters filled in', () => {
    for (const name of names) {
      const params = Object.fromEntries(routeParamNames(name).map((p) => [p, `${p}-x`]))
      const path = resolveMostPath(name, params)
      expect(path.startsWith('/'), name).toBe(true)
      expect(path, name).not.toContain(':')
    }
  })

  it('has no two routes of one app at the same address', () => {
    for (const [group, routes] of Object.entries(routeGroups)) {
      const shapes = Object.values(routes).map((path) => path.replace(/:[A-Za-z]+/g, ':'))
      expect(new Set(shapes).size, group).toBe(shapes.length)
    }
  })

  it('keeps the route names of the panel and the blog apart', () => {
    const panel = Object.keys(panelRoutes)
    expect(Object.keys(blogRoutes).every((name) => name.startsWith('blog.'))).toBe(true)
    expect(panel.some((name) => name.startsWith('blog.'))).toBe(false)
  })

  it('uses Polish, lowercase addresses (a–z, 0–9, hyphens) whatever the interface language', () => {
    for (const path of Object.values(mostRoutes)) {
      for (const segment of path.split('/').filter((s) => s && !s.startsWith(':'))) {
        expect(segment).toMatch(/^[a-z0-9]+(-[a-z0-9]+)*$/)
      }
    }
  })

  it('builds addresses from names and encodes the parameters', () => {
    expect(mostPath('home')).toBe('/')
    expect(mostPath('content.recipes', { workspace: 'rondelek' })).toBe('/rondelek/przepisy')
    expect(mostPath('content.recipe', { workspace: 'rondelek', recipe: 'zurek' })).toBe(
      '/rondelek/przepisy/zurek',
    )
    expect(mostPath('content.categories', { workspace: 'rondelek' })).toBe('/rondelek/kategorie')
    expect(mostPath('blog.recipe', { slug: 'a b' })).toBe('/przepisy/a%20b')
    expect(() => resolveMostPath('content.recipe', { workspace: 'rondelek' })).toThrow(/recipe/)
  })

  it('is typed: a wrong name or a missing parameter does not compile', () => {
    expectTypeOf(mostPath<'home'>).parameters.toEqualTypeOf<['home']>()
    expectTypeOf(mostPath<'content.recipe'>).parameters.toEqualTypeOf<
      ['content.recipe', { workspace: string; recipe: string }]
    >()
    // @ts-expect-error unknown route name
    expect(() => mostPath('content.recipez')).toThrow()
    // @ts-expect-error missing parameter
    expect(() => mostPath('content.recipe', { workspace: 'rondelek' })).toThrow()
    // @ts-expect-error a route without parameters takes none
    mostPath('auth.signIn', { workspace: 'x' })
  })
})

describe('reserved workspace slugs', () => {
  // The list of the API (Most.Core), read from its source: one list for both sides.
  const source = readFileSync(
    new URL(
      '../../../../src/Most.Core/Entities/Workspaces/WorkspaceReservedSlugs.cs',
      import.meta.url,
    ),
    'utf8',
  )
  const reserved = new Set(
    [...(source.split('ToFrozenSet(')[1] ?? '').matchAll(/"([^"]+)"/g)].map((m) => m[1]),
  )

  it('reserves every static first segment of the panel routes and of the old addresses', () => {
    expect(reserved.size).toBeGreaterThan(10)
    const firstSegments = [...Object.values(panelRoutes), ...legacyPaths]
      .map((path) => path.split('/')[1] ?? '')
      .filter((segment) => segment !== '' && !segment.startsWith(':'))
    for (const segment of new Set(firstSegments)) {
      expect(reserved, `"${segment}" must be in WorkspaceReservedSlugs.cs`).toContain(segment)
    }
  })
})

describe('applyRouteMap (pages:resolved)', () => {
  const page = (name: string | undefined, path: string, children?: RoutePage[]): RoutePage => ({
    name,
    path,
    file: `${name ?? 'layout'}.vue`,
    children,
  })

  /** Every panel route as Nuxt scans the pages (English files, nested workspace routes). */
  function panelPages(): RoutePage[] {
    return [
      page('home', '/'),
      page('auth.signIn', '/sign-in'),
      page('auth.forbidden', '/forbidden'),
      page('account.password', '/account/password'),
      page('operator.workspaces', '/operator/workspaces'),
      page('operator.users', '/operator/users'),
      page('operator.userNew', '/operator/users/new'),
      page('legacy', '/legacy'),
      page(undefined, '/:workspace()', [
        page('workspace.overview', ''),
        page('workspace.members', 'members'),
        page('site.settings', 'site'),
        page('content.categories', 'categories'),
        page('content.recipes', 'recipes'),
        page('content.recipeNew', 'recipes/new'),
        page('content.recipe', 'recipes/:recipe()'),
      ]),
    ]
  }

  it('writes absolute paths at the top and paths relative to the parent for children', () => {
    const pages = panelPages()

    applyRouteMap(pages, { group: 'panel', legacy: { name: 'legacy', paths: legacyPaths } })

    expect(pages.find((p) => p.name === 'operator.userNew')?.path).toBe(
      '/operator/uzytkownicy/nowy',
    )
    const workspace = pages.find((p) => p.children)!
    expect(workspace.path).toBe('/:workspace')
    expect(Object.fromEntries(workspace.children!.map((c) => [c.name, c.path]))).toEqual({
      'workspace.overview': '',
      'workspace.members': 'zespol',
      'site.settings': 'blog',
      'content.categories': 'kategorie',
      'content.recipes': 'przepisy',
      'content.recipeNew': 'przepisy/nowy',
      'content.recipe': 'przepisy/:recipe',
    })
    const legacy = pages.find((p) => p.name === 'legacy')!
    expect(legacy.path).toBe(legacyPaths[0])
    expect(legacy.alias).toEqual(legacyPaths.slice(1))
  })

  it('fails the build when a child’s path does not start with its parent’s', () => {
    // An Operator Center page (/operator/uzytkownicy) put under the workspace route.
    const pages = panelPages().filter((p) => p.name !== 'operator.users')
    pages.find((p) => p.children)!.children!.push(page('operator.users', 'users'))

    expect(() =>
      applyRouteMap(pages, { group: 'panel', legacy: { name: 'legacy', paths: legacyPaths } }),
    ).toThrow(/does not start with the path of its parent route "\/:workspace"/)
  })

  it('fails the build for a page whose name is not in the map', () => {
    const pages = [...panelPages(), page('content.recipeEdit', '/x')]

    expect(() =>
      applyRouteMap(pages, { group: 'panel', legacy: { name: 'legacy', paths: legacyPaths } }),
    ).toThrow(/"content.recipeEdit" is not in the "panel" route map/)
  })

  it('fails the build for a route of the map without a page', () => {
    const pages = panelPages().filter((p) => p.name !== 'auth.forbidden')

    expect(() =>
      applyRouteMap(pages, { group: 'panel', legacy: { name: 'legacy', paths: legacyPaths } }),
    ).toThrow(/routes without a page: auth.forbidden/)
  })

  it('fails the build for two pages of one route', () => {
    const pages = [...panelPages(), page('home', '/start')]

    expect(() =>
      applyRouteMap(pages, { group: 'panel', legacy: { name: 'legacy', paths: legacyPaths } }),
    ).toThrow(/two pages/)
  })
})
