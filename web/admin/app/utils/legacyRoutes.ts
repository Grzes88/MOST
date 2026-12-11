// Old addresses of the panel (before 006a: English, workspace and recipe by id) and where they lead now, so
// bookmarks and links in e-mails keep working. The only file with path strings besides the route map
// (allowed by the most/no-route-strings lint rule).
import type { LocationQuery } from 'vue-router'
import { mostPath } from '../../../shared/routes/map'

/** Answered by pages/legacy.vue (the first is its route, the rest aliases; routes/module.ts). */
export const LEGACY_ROUTE_NAME = 'legacy'
export const legacyPaths = [
  '/w/:legacy(.*)*',
  '/sign-in',
  '/forbidden',
  '/account/password',
  '/operator/users',
  '/operator/users/new',
  '/operator/workspaces',
] as const

type Query = LocationQuery

/** Where an old address leads: a new path at once, or a workspace (and recipe) the API has to name first. */
export type LegacyTarget =
  | { kind: 'path'; path: string; query: Query }
  | {
      kind: 'workspace'
      workspaceId: string
      page: 'overview' | 'members' | 'recipes' | 'categories' | 'recipeNew' | 'recipe'
      recipeId?: string
      query: Query
    }

const STATIC: Record<string, () => string> = {
  '/sign-in': () => mostPath('auth.signIn'),
  '/forbidden': () => mostPath('auth.forbidden'),
  '/account/password': () => mostPath('account.password'),
  '/operator/users': () => mostPath('operator.users'),
  '/operator/users/new': () => mostPath('operator.userNew'),
  '/operator/workspaces': () => mostPath('operator.workspaces'),
}

/** Reads an old address; anything unknown leads to the start page. */
export function legacyTarget(path: string, query: Query = {}): LegacyTarget {
  const clean = path.length > 1 ? path.replace(/\/+$/, '') : path
  const direct = STATIC[clean]
  if (direct) {
    return { kind: 'path', path: direct(), query }
  }

  const [, w, workspaceId, section, item, ...rest] = clean.split('/')
  if (w !== 'w' || !workspaceId || rest.length > 0) {
    return { kind: 'path', path: mostPath('home'), query: {} }
  }
  if (section === undefined) {
    return { kind: 'workspace', workspaceId, page: 'overview', query }
  }
  if (section === 'members' && item === undefined) {
    return { kind: 'workspace', workspaceId, page: 'members', query }
  }
  if (section === 'recipes') {
    if (item === undefined) {
      // The tabs were ?tab=categories; categories have their own address now.
      const { tab, ...others } = query
      return tab === 'categories'
        ? { kind: 'workspace', workspaceId, page: 'categories', query: others }
        : { kind: 'workspace', workspaceId, page: 'recipes', query: others }
    }
    if (item === 'new') {
      return { kind: 'workspace', workspaceId, page: 'recipeNew', query }
    }
    return { kind: 'workspace', workspaceId, page: 'recipe', recipeId: item, query }
  }
  return { kind: 'workspace', workspaceId, page: 'overview', query: {} }
}

/** The new path of an old workspace address, once the API has named the slugs. */
export function legacyWorkspacePath(
  target: Extract<LegacyTarget, { kind: 'workspace' }>,
  workspace: string,
  recipe: string | null,
): string {
  switch (target.page) {
    case 'overview':
      return mostPath('workspace.overview', { workspace })
    case 'members':
      return mostPath('workspace.members', { workspace })
    case 'recipes':
      return mostPath('content.recipes', { workspace })
    case 'categories':
      return mostPath('content.categories', { workspace })
    case 'recipeNew':
      return mostPath('content.recipeNew', { workspace })
    case 'recipe':
      return recipe
        ? mostPath('content.recipe', { workspace, recipe })
        : mostPath('content.recipes', { workspace })
  }
}
