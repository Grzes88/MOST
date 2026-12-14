// The Delivery API model the blog reads (docs/api/delivery.md). Only fields the blog uses are listed; the API may
// add more (the blog ignores them). Pure types, shared by the build (nuxt.config.ts) and the app.

export interface DeliveryPaged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface DeliveryImageVariant {
  url: string
  width: number
  height: number
}

export interface DeliveryImage {
  alt: string
  width: number
  height: number
  variants: DeliveryImageVariant[]
}

export interface DeliveryCategoryRef {
  name: string
  slug: string
}

export type DeliveryDifficulty = 'Easy' | 'Medium' | 'Hard'

export interface DeliveryTimes {
  prepMinutes: number | null
  cookMinutes: number | null
  totalMinutes: number | null
  prepTime: string | null
  cookTime: string | null
  totalTime: string | null
}

export interface DeliveryRecipeListItem {
  slug: string
  title: string
  summary: string | null
  image: DeliveryImage | null
  category: DeliveryCategoryRef | null
  tags: string[]
  servings: number | null
  difficulty: DeliveryDifficulty | null
  times: DeliveryTimes
  publishedAt: string
  updatedAt: string
}

export interface DeliveryIngredient {
  key: string
  quantity: number | null
  unit: string | null
  name: string
  note: string | null
  group: string | null
  text: string
}

export interface DeliveryStep {
  text: string
  timerSeconds: number | null
  timerLabel: string | null
  ingredientKeys: string[]
}

export interface DeliveryRecipe extends DeliveryRecipeListItem {
  language: string
  ingredients: DeliveryIngredient[]
  steps: DeliveryStep[]
  tip: string | null
  seo: { title: string; description: string | null }
}

export interface DeliveryCategory {
  name: string
  slug: string
  recipeCount: number
}

export interface DeliverySocialLinks {
  youTube: string | null
  instagram: string | null
  facebook: string | null
  tikTok: string | null
  pinterest: string | null
}

export interface DeliverySite {
  name: string
  tagline: string | null
  accentColor: string
  contactEmail: string | null
  socialLinks: DeliverySocialLinks
  about: string | null
  privacyPolicy: string | null
  domain: string | null
  language: string
  nextPublishAt: string | null
}

export interface DeliveryRedirect {
  from: string
  to: string
}
