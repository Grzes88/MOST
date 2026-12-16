// Delivery API client of the blog build. Runs only at build time (nuxt.config.ts hooks and the server plugin used by
// prerendering), never in the reader's browser. The build key goes only into the X-Most-Build-Key request header:
// it is never logged, never part of an error message and never returned (docs/api/delivery.md, "Klucz budowania").
import type {
  DeliveryCategory,
  DeliveryPaged,
  DeliveryRecipe,
  DeliveryRecipeListItem,
  DeliveryRedirect,
  DeliverySite,
} from './types'

/** Fetches one Delivery API path (relative to `api/delivery/{workspace}/`) and returns its JSON. */
export type DeliveryTransport = (path: string, headers: Record<string, string>) => Promise<unknown>

export interface DeliveryClientOptions {
  transport: DeliveryTransport
  buildKey?: string
}

export interface DeliveryClient {
  site(): Promise<DeliverySite>
  categories(): Promise<DeliveryCategory[]>
  recipes(): Promise<DeliveryRecipeListItem[]>
  recipe(slug: string): Promise<DeliveryRecipe>
  related(slug: string, limit?: number): Promise<DeliveryRecipeListItem[]>
  redirects(): Promise<DeliveryRedirect[]>
}

export class DeliveryError extends Error {
  constructor(
    readonly path: string,
    readonly status: number,
  ) {
    super(`Delivery API: ${path} answered ${status}.`)
    this.name = 'DeliveryError'
  }
}

const PAGE_SIZE = 100
/** A guard against a paging loop: 100 pages of 100 is far beyond one blog. */
const MAX_PAGES = 100

export function createDeliveryClient(options: DeliveryClientOptions): DeliveryClient {
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (options.buildKey) {
    headers['X-Most-Build-Key'] = options.buildKey
  }
  // Each path once per build: pages and the build hooks ask for the same data.
  const cache = new Map<string, Promise<unknown>>()

  const get = <T>(path: string): Promise<T> => {
    let pending = cache.get(path)
    if (!pending) {
      pending = options.transport(path, headers)
      cache.set(path, pending)
      pending.catch(() => cache.delete(path))
    }
    return pending as Promise<T>
  }

  const all = async <T>(path: string): Promise<T[]> => {
    const items: T[] = []
    const separator = path.includes('?') ? '&' : '?'
    for (let page = 1; page <= MAX_PAGES; page++) {
      const result = await get<DeliveryPaged<T>>(
        `${path}${separator}page=${page}&pageSize=${PAGE_SIZE}`,
      )
      items.push(...result.items)
      if (page >= result.totalPages) {
        return items
      }
    }
    throw new Error(`Delivery API: ${path} has more than ${MAX_PAGES} pages.`)
  }

  const slugPath = (slug: string) => `recipes/${encodeURIComponent(slug)}`

  return {
    site: () => get<DeliverySite>('site'),
    categories: () => all<DeliveryCategory>('categories?type=Recipe'),
    recipes: () => all<DeliveryRecipeListItem>('recipes'),
    recipe: (slug) => get<DeliveryRecipe>(slugPath(slug)),
    related: (slug, limit = 3) =>
      get<DeliveryRecipeListItem[]>(`${slugPath(slug)}/related?limit=${limit}`),
    redirects: () => all<DeliveryRedirect>('redirects?type=Recipe'),
  }
}

/** The real API: `{baseUrl}/api/delivery/{workspace}/{path}`; redirects are not followed (the blog asks for current slugs). */
export function httpTransport(baseUrl: string, workspace: string): DeliveryTransport {
  const root = `${baseUrl.replace(/\/+$/, '')}/api/delivery/${encodeURIComponent(workspace)}/`
  return async (path, headers) => {
    const response = await fetch(root + path, { headers, redirect: 'manual' })
    if (!response.ok) {
      throw new DeliveryError(path, response.status)
    }
    return response.json()
  }
}
