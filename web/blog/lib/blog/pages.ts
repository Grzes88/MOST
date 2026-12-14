// Every page the blog generates, from the data: the prerender list (nuxt.config.ts) and sitemap.xml come from here,
// so they cannot disagree. Addresses only from the route map (web/shared/routes/map.ts).
import { mostPath } from '../../../shared/routes/map'
import type { DeliveryRecipeListItem, DeliverySite, DeliveryCategory } from '../delivery/types'
import { recipesByTag } from './view'

/** Recipes on one list page (all recipes, a category, a tag). */
export const LIST_PAGE_SIZE = 24
/** Newest recipes on the home page, under the featured one. */
export const HOME_LATEST = 6

export type ListKind = 'recipes' | 'category' | 'tag'

export interface BlogPage {
  path: string
  /** Last change of what the page shows (ISO 8601), for sitemap.xml. */
  lastmod: string | null
  /** In sitemap.xml (the search page is not). */
  indexed: boolean
}

export function pageCount(total: number): number {
  return Math.max(1, Math.ceil(total / LIST_PAGE_SIZE))
}

export function pageItems<T>(items: T[], page: number): T[] {
  return items.slice((page - 1) * LIST_PAGE_SIZE, page * LIST_PAGE_SIZE)
}

/** Address of a list page: page 1 is the list itself (`/przepisy`), later pages `/przepisy/strona/2`, `/kategorie/zupy/2`. */
export function listPagePath(kind: ListKind, page: number, slug = ''): string {
  const number = String(page)
  switch (kind) {
    case 'recipes':
      return page <= 1 ? mostPath('blog.recipes') : mostPath('blog.recipesPage', { page: number })
    case 'category':
      return page <= 1
        ? mostPath('blog.category', { slug })
        : mostPath('blog.categoryPage', { slug, page: number })
    case 'tag':
      return page <= 1
        ? mostPath('blog.tag', { slug })
        : mostPath('blog.tagPage', { slug, page: number })
  }
}

/** A page number from the address: a whole number from 2 up (page 1 has no number in its address), else null. */
export function parsePageNumber(value: unknown): number | null {
  if (typeof value !== 'string' || !/^[1-9]\d{0,3}$/.test(value)) return null
  const number = Number(value)
  return number >= 2 ? number : null
}

const latest = (recipes: DeliveryRecipeListItem[]): string | null =>
  recipes.reduce<string | null>(
    (max, recipe) => (max === null || recipe.updatedAt > max ? recipe.updatedAt : max),
    null,
  )

function listPages(kind: ListKind, recipes: DeliveryRecipeListItem[], slug?: string): BlogPage[] {
  return Array.from({ length: pageCount(recipes.length) }, (_, index) => ({
    path: listPagePath(kind, index + 1, slug),
    lastmod: latest(pageItems(recipes, index + 1)),
    indexed: true,
  }))
}

/** All pages of the blog, home first. */
export function blogPages(
  site: Pick<DeliverySite, 'about' | 'privacyPolicy'>,
  categories: DeliveryCategory[],
  recipes: DeliveryRecipeListItem[],
): BlogPage[] {
  const pages: BlogPage[] = [
    { path: mostPath('blog.home'), lastmod: latest(recipes), indexed: true },
    ...listPages('recipes', recipes),
    ...recipes.map((recipe) => ({
      path: mostPath('blog.recipe', { slug: recipe.slug }),
      lastmod: recipe.updatedAt,
      indexed: true,
    })),
  ]
  for (const category of categories) {
    const inCategory = recipes.filter((recipe) => recipe.category?.slug === category.slug)
    if (inCategory.length > 0) pages.push(...listPages('category', inCategory, category.slug))
  }
  for (const { tag, recipes: tagged } of recipesByTag(recipes).values()) {
    pages.push(...listPages('tag', tagged, tag.slug))
  }
  pages.push({ path: mostPath('blog.search'), lastmod: null, indexed: false })
  if (site.about?.trim()) pages.push({ path: mostPath('blog.about'), lastmod: null, indexed: true })
  if (site.privacyPolicy?.trim()) {
    pages.push({ path: mostPath('blog.privacy'), lastmod: null, indexed: true })
  }
  return pages
}
