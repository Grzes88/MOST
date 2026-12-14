import { describe, expect, it } from 'vitest'
import { toSearchEntry } from '~~/lib/blog/view'
import { searchRecipes, searchStem } from '~/utils/search'
import { fixtureClient } from './support'

async function index() {
  const client = fixtureClient()
  const recipes = await client.recipes()
  return Promise.all(recipes.map(async (recipe) => toSearchEntry(await client.recipe(recipe.slug))))
}

describe('search', () => {
  it('finds without diacritics and across Polish endings', async () => {
    const entries = await index()
    expect(searchRecipes(entries, 'zurek').map((entry) => entry.slug)).toEqual([
      'zurek-na-domowym-zakwasie',
    ])
    const soups = searchRecipes(entries, 'zupa').map((entry) => entry.slug)
    expect(soups).toHaveLength(4)
    expect(soups).toContain('krem-z-dyni-z-imbirem')
  })

  it('needs every word and searches ingredients and tags', async () => {
    const entries = await index()
    expect(searchRecipes(entries, 'kiełbasa majeranek').map((entry) => entry.slug)).toEqual([
      'zurek-na-domowym-zakwasie',
    ])
    expect(searchRecipes(entries, 'wege').length).toBeGreaterThan(0)
    expect(searchRecipes(entries, 'zupa sernik')).toEqual([])
    expect(searchRecipes(entries, '   ')).toEqual([])
  })

  it('puts title matches first', async () => {
    const entries = await index()
    const results = searchRecipes(entries, 'zakwas').map((entry) => entry.slug)
    expect(results.slice(0, 2).sort()).toEqual([
      'barszcz-czerwony-na-zakwasie',
      'zurek-na-domowym-zakwasie',
    ])
  })

  it('stems by one letter from four letters, by two from six', () => {
    expect(searchStem('majeranek')).toBe('majeran')
    expect(searchStem('zupa')).toBe('zup')
    expect(searchStem('jaj')).toBe('jaj')
  })
})
