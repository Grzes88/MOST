// Everything the blog is built from, loaded once at the start of `nuxt generate` (nuxt.config.ts): the list of
// pages to prerender and the files written after them come from this one snapshot.
import type { DeliveryClient } from '../delivery/client'
import type {
  DeliveryCategory,
  DeliveryRecipe,
  DeliveryRecipeListItem,
  DeliveryRedirect,
  DeliverySite,
} from '../delivery/types'

export interface BlogBuildData {
  site: DeliverySite
  categories: DeliveryCategory[]
  /** Visible recipes, newest first. */
  recipes: DeliveryRecipeListItem[]
  /** Full recipes by slug (the search index needs the ingredient names). */
  details: Map<string, DeliveryRecipe>
  redirects: DeliveryRedirect[]
}

export async function loadBuildData(client: DeliveryClient): Promise<BlogBuildData> {
  const [site, categories, recipes, redirects] = await Promise.all([
    client.site(),
    client.categories(),
    client.recipes(),
    client.redirects(),
  ])
  const details = new Map<string, DeliveryRecipe>()
  // A few at a time: the build key allows 1200 requests a minute, one blog has tens of recipes.
  for (let index = 0; index < recipes.length; index += 8) {
    const batch = await Promise.all(
      recipes.slice(index, index + 8).map((recipe) => client.recipe(recipe.slug)),
    )
    for (const recipe of batch) details.set(recipe.slug, recipe)
  }
  return { site, categories, recipes, details, redirects }
}
