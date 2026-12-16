// The data of each page of the blog, from the Delivery API, trimmed to what the page shows (view.ts). Used while
// pages are prerendered (app/plugins/blog.server.ts); the reader's browser only gets the results (HTML, _payload).
import type { DeliveryClient } from '../delivery/client'
import type { DeliveryRecipeListItem } from '../delivery/types'
import { HOME_LATEST, pageCount, pageItems } from './pages'
import {
  recipesByTag,
  toCardView,
  toCategoryViews,
  toFeaturedView,
  toRecipeView,
  toSiteView,
  type CategoryLinkView,
  type FeaturedRecipeView,
  type LayoutView,
  type RecipeCardView,
  type RecipeView,
  type TagView,
} from './view'

export interface HomeData {
  featured: FeaturedRecipeView | null
  latest: RecipeCardView[]
  hasMore: boolean
}

export interface ListData {
  cards: RecipeCardView[]
  page: number
  pageCount: number
  total: number
}

export interface CategoryData extends ListData {
  category: CategoryLinkView
}

export interface TagData extends ListData {
  tag: TagView
}

export interface RecipeData {
  recipe: RecipeView
  related: RecipeCardView[]
}

export interface BlogData {
  layout(): Promise<LayoutView>
  home(): Promise<HomeData>
  recipes(page: number): Promise<ListData | null>
  category(slug: string, page: number): Promise<CategoryData | null>
  tag(slug: string, page: number): Promise<TagData | null>
  recipe(slug: string): Promise<RecipeData | null>
  /** Markdown of "O blogu" or of the privacy policy, null when not written. */
  text(kind: 'about' | 'privacy'): Promise<string | null>
}

function list(recipes: DeliveryRecipeListItem[], page: number): ListData | null {
  const pages = pageCount(recipes.length)
  if (page < 1 || page > pages || (page > 1 && recipes.length === 0)) return null
  return {
    cards: pageItems(recipes, page).map(toCardView),
    page,
    pageCount: pages,
    total: recipes.length,
  }
}

export function createBlogData(client: DeliveryClient, now = () => new Date()): BlogData {
  return {
    async layout() {
      const [site, categories] = await Promise.all([client.site(), client.categories()])
      return {
        site: toSiteView(site),
        categories: toCategoryViews(categories),
        year: now().getFullYear(),
      }
    },
    async home() {
      const recipes = await client.recipes()
      const [first, ...rest] = recipes
      return {
        featured: first ? toFeaturedView(first) : null,
        latest: rest.slice(0, HOME_LATEST).map(toCardView),
        hasMore: recipes.length > HOME_LATEST + 1,
      }
    },
    async recipes(page) {
      return list(await client.recipes(), page)
    },
    async category(slug, page) {
      const [categories, recipes] = await Promise.all([client.categories(), client.recipes()])
      const category = categories.find((item) => item.slug === slug)
      const inCategory = recipes.filter((recipe) => recipe.category?.slug === slug)
      if (!category || inCategory.length === 0) return null
      const data = list(inCategory, page)
      return data && { ...data, category: { name: category.name, slug: category.slug } }
    },
    async tag(slug, page) {
      const entry = recipesByTag(await client.recipes()).get(slug)
      if (!entry) return null
      const data = list(entry.recipes, page)
      return data && { ...data, tag: entry.tag }
    },
    async recipe(slug) {
      const recipes = await client.recipes()
      if (!recipes.some((recipe) => recipe.slug === slug)) return null
      const [recipe, related] = await Promise.all([client.recipe(slug), client.related(slug)])
      return { recipe: toRecipeView(recipe), related: related.map(toCardView) }
    },
    async text(kind) {
      const site = await client.site()
      const markdown = kind === 'about' ? site.about : site.privacyPolicy
      return markdown?.trim() ? markdown : null
    },
  }
}
