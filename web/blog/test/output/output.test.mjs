// Checks of the generated site (after `npm run generate:fixture`, in CI with a dummy MOST_BUILD_KEY):
// the recipe HTML holds the whole recipe and JSON-LD Google can read, the build key is nowhere in the output,
// and the payload holds view models, not API responses. Run: npm run check:output.
import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { describe, it } from 'node:test'
import assert from 'node:assert/strict'

const OUTPUT = new URL('../../.output/public/', import.meta.url)
const output = (path) => readFileSync(new URL(path, OUTPUT), 'utf8')
const RECIPE = 'przepisy/zurek-na-domowym-zakwasie/index.html'

// Google Search Central, Recipe: required, then recommended properties.
const REQUIRED = ['name', 'image']
const RECOMMENDED = [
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

function jsonLd(html) {
  return [...html.matchAll(/<script type="application\/ld\+json"[^>]*>([\s\S]*?)<\/script>/g)].map(
    ([, text]) => JSON.parse(text),
  )
}

function files(dir) {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name)
    return statSync(path).isDirectory() ? files(path) : [path]
  })
}

describe('recipe page', () => {
  const html = output(RECIPE)

  it('has Recipe JSON-LD with the fields Google requires and recommends', () => {
    const recipe = jsonLd(html).find((item) => item['@type'] === 'Recipe')
    assert.ok(recipe, 'no Recipe JSON-LD')
    assert.equal(recipe['@context'], 'https://schema.org')
    for (const field of [...REQUIRED, ...RECOMMENDED]) {
      assert.ok(recipe[field] !== undefined && recipe[field] !== '', `missing ${field}`)
    }
    assert.ok(
      Array.isArray(recipe.image) && recipe.image.every((url) => url.startsWith('https://')),
    )
    assert.match(recipe.totalTime, /^PT(\d+H)?(\d+M)?$/)
    assert.ok(recipe.recipeIngredient.length > 0)
    assert.ok(recipe.recipeInstructions.every((step) => step['@type'] === 'HowToStep' && step.text))
  })

  it('has BreadcrumbList JSON-LD', () => {
    const crumbs = jsonLd(html).find((item) => item['@type'] === 'BreadcrumbList')
    assert.ok(crumbs)
    assert.deepEqual(
      crumbs.itemListElement.map((item) => item.position),
      crumbs.itemListElement.map((_, index) => index + 1),
    )
  })

  it('holds the whole recipe in semantic HTML', () => {
    assert.match(html, /<h1[^>]*>Żurek na domowym zakwasie<\/h1>/)
    assert.match(html, /<ul[^>]*>[\s\S]*zakwasu na żurek[\s\S]*<\/ul>/)
    assert.match(html, /<ol[^>]*>[\s\S]*id="krok-6"[\s\S]*<\/ol>/)
    assert.match(html, /<time datetime="2026-12-12[^"]*"/)
    assert.match(
      html,
      /<link rel="canonical" href="https:\/\/blog\.example\/przepisy\/zurek-na-domowym-zakwasie">/,
    )
    assert.ok(!html.includes('v-html'))
  })

  it('sends view models, not whole API responses', () => {
    const payload = html.match(
      /<script type="application\/json"[^>]*id="__NUXT_DATA__"[^>]*>([\s\S]*?)<\/script>/,
    )
    assert.ok(payload, 'no payload')
    for (const field of [
      'ingredientKey',
      'socialLinks',
      'privacyPolicy',
      'nextPublishAt',
      'variants',
    ]) {
      assert.ok(!payload[1].includes(`"${field}"`), `payload has ${field}`)
    }
  })
})

describe('whole output', () => {
  const all = files(OUTPUT.pathname.replace(/^\/([A-Za-z]:)/, '$1'))

  it('never contains the build key', () => {
    const key = process.env.MOST_BUILD_KEY
    if (!key) return
    for (const path of all) {
      assert.ok(!readFileSync(path).includes(key), `build key in ${path}`)
    }
  })

  it('home has WebSite JSON-LD; robots.txt and sitemap.xml are there', () => {
    assert.ok(jsonLd(output('index.html')).some((item) => item['@type'] === 'WebSite'))
    assert.match(
      output('robots.txt'),
      /^User-agent: \*\nAllow: \/\n\nSitemap: https:\/\/blog\.example\/sitemap\.xml\n$/,
    )
    assert.match(
      output('sitemap.xml'),
      /<loc>https:\/\/blog\.example\/przepisy\/zurek-na-domowym-zakwasie<\/loc>/,
    )
  })

  it('loads nothing from other origins and sets no cookies', () => {
    for (const path of all.filter((file) => file.endsWith('.html'))) {
      const html = readFileSync(path, 'utf8')
      assert.ok(
        !/<(script|link)[^>]+(src|href)="https?:\/\/(?!blog\.example)/.test(html),
        `external asset in ${path}`,
      )
      assert.ok(!html.includes('document.cookie'), `cookie in ${path}`)
    }
    const csp = JSON.parse(output('staticwebapp.config.json')).globalHeaders[
      'Content-Security-Policy'
    ]
    assert.ok(!csp.includes('unsafe-inline') && !csp.includes('*'))
  })
})
