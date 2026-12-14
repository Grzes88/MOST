// A stand-in for the Delivery API, read from JSON files (test/fixtures/delivery): CI and screenshots build the blog
// without network. Answers the same paths as the API with the same shapes (paging, related, 404).
// Files: site.json, categories.json (array), redirects.json (array), recipes/<slug>.json (full recipes).
import { readFile, readdir } from 'node:fs/promises'
import { join } from 'node:path'
import { DeliveryError, type DeliveryTransport } from './client'
import type { DeliveryRecipe, DeliveryRecipeListItem } from './types'

const readJson = async <T>(file: string): Promise<T> =>
  JSON.parse(await readFile(file, 'utf8')) as T

function toListItem(recipe: DeliveryRecipe): DeliveryRecipeListItem {
  const { slug, title, summary, image, category, tags, servings, difficulty, times } = recipe
  return {
    slug,
    title,
    summary,
    image,
    category,
    tags,
    servings,
    difficulty,
    times,
    publishedAt: recipe.publishedAt,
    updatedAt: recipe.updatedAt,
  }
}

function paged<T>(items: T[], query: URLSearchParams, defaultSize: number) {
  const page = Number(query.get('page') ?? 1)
  const pageSize = Number(query.get('pageSize') ?? defaultSize)
  return {
    items: items.slice((page - 1) * pageSize, page * pageSize),
    page,
    pageSize,
    totalCount: items.length,
    totalPages: Math.max(1, Math.ceil(items.length / pageSize)),
  }
}

export function fixtureTransport(dir: string): DeliveryTransport {
  let recipes: Promise<DeliveryRecipe[]> | undefined
  const loadRecipes = () =>
    (recipes ??= readdir(join(dir, 'recipes')).then(async (files) => {
      const all = await Promise.all(
        files
          .filter((file) => file.endsWith('.json'))
          .map((file) => readJson<DeliveryRecipe>(join(dir, 'recipes', file))),
      )
      return all.sort((a, b) => b.publishedAt.localeCompare(a.publishedAt))
    }))

  return async (path) => {
    const [route = '', search = ''] = path.split('?')
    const query = new URLSearchParams(search)
    const parts = route.split('/').map(decodeURIComponent)

    if (route === 'site') return readJson(join(dir, 'site.json'))
    if (route === 'categories')
      return paged(await readJson<unknown[]>(join(dir, 'categories.json')), query, 100)
    if (route === 'redirects')
      return paged(await readJson<unknown[]>(join(dir, 'redirects.json')), query, 100)

    const all = await loadRecipes()
    if (route === 'recipes') {
      return paged(all.map(toListItem), query, 20)
    }
    const recipe = all.find((item) => item.slug === parts[1])
    if (parts[0] === 'recipes' && recipe && parts.length === 2) {
      return recipe
    }
    if (parts[0] === 'recipes' && recipe && parts[2] === 'related') {
      const limit = Number(query.get('limit') ?? 3)
      return all
        .filter(
          (item) => item.slug !== recipe.slug && item.category?.slug === recipe.category?.slug,
        )
        .slice(0, limit)
        .map(toListItem)
    }
    throw new DeliveryError(path, 404)
  }
}
