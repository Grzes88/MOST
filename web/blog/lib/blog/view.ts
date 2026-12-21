// What each page of the blog gets from the Delivery API: only the fields it shows (the generated HTML and _payload.json
// carry these, never whole API answers). Pure functions; tests in test/unit/view.test.ts.
import type {
  DeliveryCategory,
  DeliveryDifficulty,
  DeliveryImage,
  DeliveryRecipe,
  DeliveryRecipeListItem,
  DeliverySite,
} from '../delivery/types'
import { foldText } from '../../../shared/text/search'
import { tagSlug } from './text'

export interface ImageView {
  src: string
  srcset: string
  width: number
  height: number
  alt: string
}

export interface CategoryLinkView {
  name: string
  slug: string
}

export interface CategoryView extends CategoryLinkView {
  count: number
}

export interface TagView {
  name: string
  slug: string
}

export type SocialNetwork = 'youTube' | 'instagram' | 'facebook' | 'tikTok' | 'pinterest'

export interface SiteView {
  name: string
  tagline: string | null
  contactEmail: string | null
  social: { network: SocialNetwork; url: string }[]
  /** Origin of the blog for canonical addresses (https://domain), or null before a domain is set. */
  origin: string | null
  language: string
  /** The pages "O blogu" and the privacy policy exist only when their text is written. */
  hasAbout: boolean
  hasPrivacy: boolean
}

/** The shell of every page: header, menu drawer, footer. */
export interface LayoutView {
  site: SiteView
  categories: CategoryView[]
  /** Year of the build, for the copyright line (the same in the HTML and after hydration). */
  year: number
}

export interface RecipeCardView {
  slug: string
  title: string
  category: CategoryLinkView | null
  totalMinutes: number | null
  servings: number | null
  image: ImageView | null
}

export interface FeaturedRecipeView extends RecipeCardView {
  summary: string | null
  difficulty: DeliveryDifficulty | null
}

export interface IngredientView {
  key: string
  quantity: number | null
  unit: string | null
  name: string
  note: string | null
}

export interface IngredientGroupView {
  name: string | null
  items: IngredientView[]
}

export interface StepView {
  text: string
  timerSeconds: number | null
  timerLabel: string | null
  ingredientKeys: string[]
}

export interface RecipeView {
  slug: string
  title: string
  summary: string | null
  image: ImageView | null
  /** Image addresses for structured data and link previews (largest first). */
  imageUrls: string[]
  category: CategoryLinkView | null
  tags: TagView[]
  servings: number | null
  difficulty: DeliveryDifficulty | null
  prepMinutes: number | null
  cookMinutes: number | null
  totalMinutes: number | null
  prepTime: string | null
  cookTime: string | null
  totalTime: string | null
  ingredientGroups: IngredientGroupView[]
  steps: StepView[]
  tip: string | null
  publishedAt: string
  updatedAt: string
  seoTitle: string
  seoDescription: string | null
  language: string
}

export interface SearchEntry {
  slug: string
  title: string
  category: string | null
  totalMinutes: number | null
  servings: number | null
  /** The smallest variant: the list shows a small thumbnail. */
  image: { src: string; alt: string } | null
  /** Title, summary, category, tags and ingredient names, folded (no diacritics, lower case). */
  text: string
}

const SOCIAL_ORDER: SocialNetwork[] = ['youTube', 'instagram', 'facebook', 'tikTok', 'pinterest']

export function toImageView(image: DeliveryImage | null): ImageView | null {
  if (!image || image.variants.length === 0) return null
  const variants = [...image.variants].sort((a, b) => a.width - b.width)
  const middle = variants.find((variant) => variant.width >= 800) ?? variants[variants.length - 1]!
  return {
    src: middle.url,
    srcset: variants.map((variant) => `${variant.url} ${variant.width}w`).join(', '),
    width: image.width,
    height: image.height,
    alt: image.alt,
  }
}

export function imageUrls(image: DeliveryImage | null): string[] {
  return image ? [...image.variants].sort((a, b) => b.width - a.width).map((v) => v.url) : []
}

export function toSiteView(site: DeliverySite): SiteView {
  return {
    name: site.name,
    tagline: site.tagline,
    contactEmail: site.contactEmail,
    social: SOCIAL_ORDER.flatMap((network) => {
      const url = site.socialLinks[network]
      return url ? [{ network, url }] : []
    }),
    origin: site.domain ? `https://${site.domain}` : null,
    language: site.language,
    hasAbout: Boolean(site.about?.trim()),
    hasPrivacy: Boolean(site.privacyPolicy?.trim()),
  }
}

/** Categories with visible recipes, in the panel's order. */
export function toCategoryViews(categories: DeliveryCategory[]): CategoryView[] {
  return categories
    .filter((category) => category.recipeCount > 0)
    .map(({ name, slug, recipeCount }) => ({ name, slug, count: recipeCount }))
}

export function toCardView(recipe: DeliveryRecipeListItem): RecipeCardView {
  return {
    slug: recipe.slug,
    title: recipe.title,
    category: recipe.category ? { name: recipe.category.name, slug: recipe.category.slug } : null,
    totalMinutes: recipe.times.totalMinutes,
    servings: recipe.servings,
    image: toImageView(recipe.image),
  }
}

export function toFeaturedView(recipe: DeliveryRecipeListItem): FeaturedRecipeView {
  return { ...toCardView(recipe), summary: recipe.summary, difficulty: recipe.difficulty }
}

export function toTagViews(tags: string[]): TagView[] {
  return tags.map((name) => ({ name, slug: tagSlug(name) })).filter((tag) => tag.slug !== '')
}

/** Ingredients in groups, in order; consecutive ingredients of one group stay together. */
export function groupIngredients(recipe: DeliveryRecipe): IngredientGroupView[] {
  const groups: IngredientGroupView[] = []
  for (const { key, quantity, unit, name, note, group } of recipe.ingredients) {
    const groupName = group?.trim() || null
    let last = groups[groups.length - 1]
    if (!last || last.name !== groupName) {
      last = { name: groupName, items: [] }
      groups.push(last)
    }
    last.items.push({ key, quantity, unit, name, note })
  }
  return groups
}

export function toRecipeView(recipe: DeliveryRecipe): RecipeView {
  return {
    slug: recipe.slug,
    title: recipe.title,
    summary: recipe.summary,
    image: toImageView(recipe.image),
    imageUrls: imageUrls(recipe.image),
    category: recipe.category ? { name: recipe.category.name, slug: recipe.category.slug } : null,
    tags: toTagViews(recipe.tags),
    servings: recipe.servings,
    difficulty: recipe.difficulty,
    prepMinutes: recipe.times.prepMinutes,
    cookMinutes: recipe.times.cookMinutes,
    totalMinutes: recipe.times.totalMinutes,
    prepTime: recipe.times.prepTime,
    cookTime: recipe.times.cookTime,
    totalTime: recipe.times.totalTime,
    ingredientGroups: groupIngredients(recipe),
    steps: recipe.steps.map(({ text, timerSeconds, timerLabel, ingredientKeys }) => ({
      text,
      timerSeconds,
      timerLabel,
      ingredientKeys,
    })),
    tip: recipe.tip,
    publishedAt: recipe.publishedAt,
    updatedAt: recipe.updatedAt,
    seoTitle: recipe.seo?.title || recipe.title,
    seoDescription: recipe.seo?.description || recipe.summary,
    language: recipe.language,
  }
}

export function toSearchEntry(recipe: DeliveryRecipe): SearchEntry {
  const parts = [
    recipe.title,
    recipe.summary ?? '',
    recipe.category?.name ?? '',
    ...recipe.tags,
    ...recipe.ingredients.map((ingredient) => ingredient.name),
  ]
  const thumbnail = smallest(recipe.image)
  return {
    slug: recipe.slug,
    title: recipe.title,
    category: recipe.category?.name ?? null,
    totalMinutes: recipe.times.totalMinutes,
    servings: recipe.servings,
    image: recipe.image && thumbnail ? { src: thumbnail, alt: recipe.image.alt } : null,
    text: foldText(parts.join(' ')),
  }
}

function smallest(image: DeliveryImage | null): string | undefined {
  return image ? [...image.variants].sort((a, b) => a.width - b.width)[0]?.url : undefined
}

/** Every distinct tag of the recipes with its recipes (newest first, as the list comes). */
export function recipesByTag(
  recipes: DeliveryRecipeListItem[],
): Map<string, { tag: TagView; recipes: DeliveryRecipeListItem[] }> {
  const byTag = new Map<string, { tag: TagView; recipes: DeliveryRecipeListItem[] }>()
  for (const recipe of recipes) {
    for (const tag of toTagViews(recipe.tags)) {
      const entry = byTag.get(tag.slug) ?? { tag, recipes: [] }
      if (!entry.recipes.includes(recipe)) entry.recipes.push(recipe)
      byTag.set(tag.slug, entry)
    }
  }
  return byTag
}
