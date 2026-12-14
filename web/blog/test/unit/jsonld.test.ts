import { describe, expect, it } from 'vitest'
import { breadcrumbJsonLd, jsonLdText, recipeJsonLd, websiteJsonLd } from '~~/lib/blog/jsonld'
import { toRecipeView } from '~~/lib/blog/view'
import { fixtureRecipe } from './support'

// Google Search Central, Recipe structured data: required and recommended properties the blog has data for.
export const GOOGLE_RECIPE_REQUIRED = ['name', 'image']
export const GOOGLE_RECIPE_RECOMMENDED = [
  'author',
  'datePublished',
  'description',
  'keywords',
  'prepTime',
  'cookTime',
  'totalTime',
  'recipeCategory',
  'recipeIngredient',
  'recipeInstructions',
  'recipeYield',
]

describe('JSON-LD', () => {
  it('Recipe has the fields Google requires and recommends', async () => {
    const recipe = toRecipeView(await fixtureRecipe())
    const data = recipeJsonLd(recipe, { origin: 'https://blog.example', blogName: 'Rondelek' })
    for (const field of [...GOOGLE_RECIPE_REQUIRED, ...GOOGLE_RECIPE_RECOMMENDED]) {
      expect(data, field).toHaveProperty(field)
    }
    expect(data['@type']).toBe('Recipe')
    expect(data.prepTime).toBe('PT30M')
    expect(data.totalTime).toBe('PT1H30M')
    expect(data.recipeYield).toBe('4')
    expect(data.recipeIngredient).toContain('500 ml zakwasu na żurek')
    expect(data.recipeIngredient).toContain('sól i pieprz (do smaku)')
    expect(data.recipeInstructions).toHaveLength(6)
    expect((data.recipeInstructions as Record<string, unknown>[])[0]).toEqual({
      '@type': 'HowToStep',
      position: 1,
      text: recipe.steps[0]?.text,
      url: 'https://blog.example/przepisy/zurek-na-domowym-zakwasie#krok-1',
    })
    expect((data.image as string[])[0]).toContain('/1600.webp')
    expect(data.author).toEqual({
      '@type': 'Organization',
      name: 'Rondelek',
      url: 'https://blog.example/',
    })
  })

  it('leaves out addresses without a domain, and empty fields', async () => {
    const recipe = { ...toRecipeView(await fixtureRecipe()), tags: [], summary: null }
    const data = recipeJsonLd(recipe, { origin: null, blogName: 'Rondelek' })
    expect(data).not.toHaveProperty('url')
    expect(data).not.toHaveProperty('keywords')
    expect(data).not.toHaveProperty('description')
  })

  it('BreadcrumbList and WebSite with SearchAction', () => {
    const crumbs = breadcrumbJsonLd(
      [
        { name: 'Przepisy', path: '/przepisy' },
        { name: 'Zupy', path: '/kategorie/zupy' },
      ],
      'https://blog.example',
    )
    expect(crumbs.itemListElement).toEqual([
      { '@type': 'ListItem', position: 1, name: 'Przepisy', item: 'https://blog.example/przepisy' },
      {
        '@type': 'ListItem',
        position: 2,
        name: 'Zupy',
        item: 'https://blog.example/kategorie/zupy',
      },
    ])
    const site = websiteJsonLd('Rondelek', 'https://blog.example')
    expect(site.potentialAction).toMatchObject({
      '@type': 'SearchAction',
      target: { urlTemplate: 'https://blog.example/szukaj?q={search_term_string}' },
    })
  })

  it('cannot close its script element', () => {
    const text = jsonLdText({ name: '</script><script>alert(1)</script>' })
    expect(text).not.toContain('</script>')
    expect(JSON.parse(text).name).toBe('</script><script>alert(1)</script>')
  })
})
