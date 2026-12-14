import { describe, expect, it } from 'vitest'
import { createBlogData } from '~~/lib/blog/pageData'
import { toImageView, toRecipeView, toSiteView } from '~~/lib/blog/view'
import type { DeliverySite } from '~~/lib/delivery/types'
import { fixtureClient, fixtureRecipe } from './support'

describe('page views', () => {
  it('builds srcset from the WebP variants and keeps the alt text', async () => {
    const recipe = await fixtureRecipe()
    const image = toImageView(recipe.image)
    expect(image?.srcset).toContain('/400.webp 400w')
    expect(image?.srcset).toContain('/1600.webp 1600w')
    expect(image?.src).toContain('/800.webp')
    expect(image?.alt).toBe(recipe.image?.alt)
    expect(toImageView(null)).toBeNull()
  })

  it('keeps only the social links that are set', () => {
    const site = toSiteView({
      name: 'Blog',
      tagline: null,
      accentColor: '#C2410C',
      contactEmail: null,
      socialLinks: {
        youTube: null,
        instagram: 'https://www.instagram.com/example',
        facebook: null,
        tikTok: null,
        pinterest: null,
      },
      about: '  ',
      privacyPolicy: 'Tekst',
      domain: 'blog.example',
      language: 'pl',
      nextPublishAt: null,
    } satisfies DeliverySite)
    expect(site.social).toEqual([
      { network: 'instagram', url: 'https://www.instagram.com/example' },
    ])
    expect(site.origin).toBe('https://blog.example')
    expect(site.hasAbout).toBe(false)
    expect(site.hasPrivacy).toBe(true)
  })

  it('groups ingredients and drops what the page does not show', async () => {
    const view = toRecipeView(await fixtureRecipe('pierogi-ruskie-jak-u-babci'))
    expect(view.ingredientGroups.map((group) => group.name)).toEqual(['Ciasto', 'Farsz'])
    expect(view).not.toHaveProperty('seo')
    expect(view.ingredientGroups[0]?.items[0]).not.toHaveProperty('text')
  })

  it('gives each page only its own data', async () => {
    const blog = createBlogData(fixtureClient(), () => new Date('2026-12-14T10:00:00Z'))
    const layout = await blog.layout()
    expect(layout.year).toBe(2026)
    expect(layout.categories.map((category) => category.slug)).not.toContain('przetwory')
    expect(JSON.stringify(layout)).not.toContain('about')

    const home = await blog.home()
    expect(home.featured?.slug).toBe('zurek-na-domowym-zakwasie')
    expect(home.latest).toHaveLength(6)
    expect(home.featured).not.toHaveProperty('tags')

    const recipe = await blog.recipe('zurek-na-domowym-zakwasie')
    expect(recipe?.related).toHaveLength(3)
    expect(recipe?.related[0]).not.toHaveProperty('summary')

    expect(await blog.recipe('nie-ma')).toBeNull()
    expect(await blog.recipes(2)).toBeNull()
    expect(await blog.category('przetwory', 1)).toBeNull()
    expect((await blog.tag('na-zakwasie', 1))?.cards).toHaveLength(2)
    expect(await blog.text('about')).toContain('O blogu')
  })
})
