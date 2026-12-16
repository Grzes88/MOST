// Structured data of the blog (schema.org as JSON-LD, spec 006 "SEO"): Recipe on a recipe page, BreadcrumbList on
// recipe and list pages, WebSite with SearchAction on the home page. test/unit/jsonld.test.ts and the build check
// (test/output/jsonld.test.mjs) pin the fields Google requires and recommends for Recipe.
import { mostPath } from '../../../shared/routes/map'
import { formatAmount } from './quantity'
import type { IngredientView, RecipeView } from './view'

type JsonLd = Record<string, unknown>

const absolute = (origin: string | null, path: string): string | undefined =>
  origin ? new URL(path, origin).href : undefined

/** One ingredient line for the base servings: `500 ml zakwasu na żurek (domowego)`. */
export function ingredientLine(ingredient: IngredientView, locale = 'pl-PL'): string {
  const amount = formatAmount(ingredient.quantity, ingredient.unit, locale).replace(/\u00a0/g, ' ')
  const note = ingredient.note ? ` (${ingredient.note})` : ''
  return [amount, ingredient.name].filter(Boolean).join(' ') + note
}

export interface RecipeJsonLdContext {
  origin: string | null
  blogName: string
}

export function recipeJsonLd(recipe: RecipeView, context: RecipeJsonLdContext): JsonLd {
  const url = absolute(context.origin, mostPath('blog.recipe', { slug: recipe.slug }))
  const blog: JsonLd = { '@type': 'Organization', name: context.blogName }
  if (context.origin) blog.url = `${context.origin}/`

  const data: JsonLd = {
    '@context': 'https://schema.org',
    '@type': 'Recipe',
    name: recipe.title,
    image: recipe.imageUrls,
    description: recipe.summary ?? undefined,
    author: blog,
    publisher: blog,
    datePublished: recipe.publishedAt,
    dateModified: recipe.updatedAt,
    inLanguage: recipe.language,
    recipeCategory: recipe.category?.name,
    keywords: recipe.tags.length ? recipe.tags.map((tag) => tag.name).join(', ') : undefined,
    recipeYield: recipe.servings ? String(recipe.servings) : undefined,
    prepTime: recipe.prepTime ?? undefined,
    cookTime: recipe.cookTime ?? undefined,
    totalTime: recipe.totalTime ?? undefined,
    recipeIngredient: recipe.ingredientGroups.flatMap((group) =>
      group.items.map((item) => ingredientLine(item)),
    ),
    recipeInstructions: recipe.steps.map((step, index) => {
      const howTo: JsonLd = { '@type': 'HowToStep', position: index + 1, text: step.text }
      if (url) howTo.url = `${url}#krok-${index + 1}`
      return howTo
    }),
    url,
  }
  return withoutEmpty(data)
}

export interface Crumb {
  name: string
  path: string
}

export function breadcrumbJsonLd(crumbs: Crumb[], origin: string | null): JsonLd {
  return {
    '@context': 'https://schema.org',
    '@type': 'BreadcrumbList',
    itemListElement: crumbs.map((crumb, index) =>
      withoutEmpty({
        '@type': 'ListItem',
        position: index + 1,
        name: crumb.name,
        item: absolute(origin, crumb.path),
      }),
    ),
  }
}

export function websiteJsonLd(name: string, origin: string | null): JsonLd {
  const data: JsonLd = { '@context': 'https://schema.org', '@type': 'WebSite', name }
  if (origin) {
    data.url = `${origin}/`
    data.potentialAction = {
      '@type': 'SearchAction',
      target: {
        '@type': 'EntryPoint',
        urlTemplate: `${origin}${mostPath('blog.search')}?q={search_term_string}`,
      },
      'query-input': 'required name=search_term_string',
    }
  }
  return data
}

/**
 * JSON for a <script type="application/ld+json">: `<` is escaped, so no text of a recipe can close the script
 * element (`</script>`) or open a comment.
 */
export function jsonLdText(data: JsonLd): string {
  return JSON.stringify(data).replace(/</g, '\\u003c')
}

function withoutEmpty(data: JsonLd): JsonLd {
  return Object.fromEntries(
    Object.entries(data).filter(
      ([, value]) =>
        value !== undefined && value !== null && !(Array.isArray(value) && value.length === 0),
    ),
  )
}
