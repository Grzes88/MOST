// The route map of MOST: every address of the panel and of the blog, by logical name. Addresses are always Polish,
// whatever the language of the interface. Pages declare only their name (definePageMeta({ name })); the path comes
// from here (routes/module.ts). Code never builds a path from strings: useMostLink(name, params).
// Conventions: docs/frontend.md, "Strony i routing". Pure TypeScript: used by the build (module) and the apps.

/** The workspace panel and the Operator Center (web/admin). */
export const panelRoutes = {
  home: '/',
  'auth.signIn': '/logowanie',
  'auth.forbidden': '/brak-dostepu',
  'account.password': '/konto/haslo',
  'operator.workspaces': '/operator/przestrzenie',
  'operator.users': '/operator/uzytkownicy',
  'operator.userNew': '/operator/uzytkownicy/nowy',
  'workspace.overview': '/:workspace',
  'workspace.members': '/:workspace/zespol',
  'site.settings': '/:workspace/blog',
  'content.recipes': '/:workspace/przepisy',
  'content.recipeNew': '/:workspace/przepisy/nowy',
  'content.recipe': '/:workspace/przepisy/:recipe',
  'content.categories': '/:workspace/kategorie',
} as const

/**
 * The client's blog (web/blog, 006c). List pages after the first: `/przepisy/strona/2` (the content slug `strona` is
 * reserved, ContentItem.ReservedSlugs), `/kategorie/zupy/2`, `/tagi/zupy/2`.
 */
export const blogRoutes = {
  'blog.home': '/',
  'blog.recipes': '/przepisy',
  'blog.recipesPage': '/przepisy/strona/:page',
  'blog.recipe': '/przepisy/:slug',
  'blog.category': '/kategorie/:slug',
  'blog.categoryPage': '/kategorie/:slug/:page',
  'blog.tag': '/tagi/:slug',
  'blog.tagPage': '/tagi/:slug/:page',
  'blog.search': '/szukaj',
  'blog.about': '/o-blogu',
  'blog.privacy': '/polityka-prywatnosci',
} as const

/** The routes of one app; the build registers exactly one group (routes/module.ts). */
export const routeGroups = { panel: panelRoutes, blog: blogRoutes } as const
export type MostRouteGroup = keyof typeof routeGroups

export const mostRoutes = { ...panelRoutes, ...blogRoutes } as const
export type MostRoutes = typeof mostRoutes
export type MostRouteName = keyof MostRoutes
export type PanelRouteName = keyof typeof panelRoutes

/** Names of the parameters in a path template: '/:workspace/przepisy/:recipe' → 'workspace' | 'recipe'. */
type ParamNames<Path extends string> = Path extends `${string}:${infer Param}/${infer Rest}`
  ? Param | ParamNames<`/${Rest}`>
  : Path extends `${string}:${infer Param}`
    ? Param
    : never

export type MostRouteParams<Name extends MostRouteName> = {
  [Key in ParamNames<MostRoutes[Name]>]: string
}

/** No second argument for a route without parameters; all its parameters for one with them. */
export type MostRouteArgs<Name extends MostRouteName> = [ParamNames<MostRoutes[Name]>] extends [
  never,
]
  ? []
  : [params: MostRouteParams<Name>]

const PARAM = /:([A-Za-z]+)/g

/** Path of a named route with its parameters filled in (encoded); throws when one is missing or empty. */
export function resolveMostPath(name: MostRouteName, params: Record<string, string> = {}): string {
  const template: string | undefined = mostRoutes[name]
  if (template === undefined) {
    throw new Error(`Unknown route "${String(name)}".`)
  }
  return template.replace(PARAM, (_, key: string) => {
    const value = params[key]
    if (!value) {
      throw new Error(`Route "${name}" needs the parameter "${key}".`)
    }
    return encodeURIComponent(value)
  })
}

/** Typed: a wrong name or a missing parameter is a TypeScript error. */
export function mostPath<Name extends MostRouteName>(
  name: Name,
  ...args: MostRouteArgs<Name>
): string {
  return resolveMostPath(name, args[0])
}

/** Names of the parameters of a route, in order. */
export function routeParamNames(name: MostRouteName): string[] {
  return [...mostRoutes[name].matchAll(PARAM)].map((match) => match[1] as string)
}
