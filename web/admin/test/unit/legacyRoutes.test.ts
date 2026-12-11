import { describe, expect, it } from 'vitest'
import { legacyTarget, legacyWorkspacePath } from '~/utils/legacyRoutes'

describe('old addresses', () => {
  it('maps the old English pages straight to the Polish ones, keeping the query', () => {
    expect(legacyTarget('/sign-in', { redirect: '/w/1' })).toEqual({
      kind: 'path',
      path: '/logowanie',
      query: { redirect: '/w/1' },
    })
    expect(legacyTarget('/operator/users/new/')).toMatchObject({
      path: '/operator/uzytkownicy/nowy',
    })
  })

  it('reads the workspace and recipe ids of /w/… addresses', () => {
    expect(legacyTarget('/w/w-1/recipes/r-1')).toEqual({
      kind: 'workspace',
      workspaceId: 'w-1',
      page: 'recipe',
      recipeId: 'r-1',
      query: {},
    })
    expect(legacyTarget('/w/w-1/recipes', { tab: 'categories', page: '2' })).toEqual({
      kind: 'workspace',
      workspaceId: 'w-1',
      page: 'categories',
      query: { page: '2' },
    })
  })

  it('sends unknown old addresses to the start page', () => {
    expect(legacyTarget('/w')).toMatchObject({ kind: 'path', path: '/' })
    expect(legacyTarget('/w/w-1/recipes/r-1/extra')).toMatchObject({ kind: 'path', path: '/' })
  })

  it('builds the new address once the slugs are known', () => {
    const recipe = legacyTarget('/w/w-1/recipes/r-1')
    if (recipe.kind !== 'workspace') throw new Error('workspace target expected')

    expect(legacyWorkspacePath(recipe, 'rondelek', 'zurek')).toBe('/rondelek/przepisy/zurek')
    expect(legacyWorkspacePath(recipe, 'rondelek', null)).toBe('/rondelek/przepisy')
  })
})
