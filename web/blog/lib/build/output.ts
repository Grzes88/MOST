// The last step of `nuxt generate` (nuxt.config.ts, Nitro "close"): writes sitemap.xml, robots.txt,
// search-index.json, build-info.json and staticwebapp.config.json (CSP with the hashes of the inline scripts of every
// generated page) into the output, from the same data the pages were built from.
import { createHash } from 'node:crypto'
import { readFileSync, readdirSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import type { BlogBuildData } from './data'
import { blogPages } from '../blog/pages'
import { buildInfoJson, robotsTxt, sitemapXml, staticWebAppConfig } from '../blog/static'
import { toSearchEntry, toSiteView } from '../blog/view'

const INLINE_SCRIPT = /<script(\s[^>]*)?>([\s\S]*?)<\/script>/gi
/** Script types the browser does not execute, so the CSP does not apply to them (Nuxt data, JSON-LD). */
const DATA_TYPES = /\btype\s*=\s*["']?(application\/json|application\/ld\+json)/i

/** 'sha256-…' sources for every executable inline script of an HTML document. */
export function inlineScriptHashes(html: string): string[] {
  const hashes: string[] = []
  for (const [, attributes = '', body = ''] of html.matchAll(INLINE_SCRIPT)) {
    if (/\ssrc\s*=/i.test(attributes) || DATA_TYPES.test(attributes) || body.length === 0) continue
    hashes.push(`'sha256-${createHash('sha256').update(body, 'utf8').digest('base64')}'`)
  }
  return hashes
}

export function htmlFiles(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true, recursive: true })
    .filter((entry) => entry.isFile() && entry.name.endsWith('.html'))
    .map((entry) => join(entry.parentPath, entry.name))
}

const HEX_COLOR = /^#[0-9a-f]{6}$/i

/**
 * The accent color of the blog (/site, contrast with white ≥ 4.5:1 checked by the API) as a stylesheet. Anything but
 * a #rrggbb color fails the build: the value goes into CSS.
 */
export function accentCss(color: string): string {
  if (!HEX_COLOR.test(color)) {
    throw new Error('The accent color of the blog is not a #rrggbb color.')
  }
  return `:root {\n  --color-accent: ${color.toLowerCase()};\n}\n`
}

/** Every image address of the data must come from the configured media origin (CSP img-src). */
export function assertImageOrigins(data: BlogBuildData, mediaOrigin: string): void {
  const urls = [...data.recipes, ...data.details.values()].flatMap(
    (recipe) => recipe.image?.variants.map((variant) => variant.url) ?? [],
  )
  const foreign = urls.find((url) => new URL(url).origin !== mediaOrigin)
  if (foreign) {
    throw new Error(
      `An image of the blog is not on the media origin ${mediaOrigin} (MOST_MEDIA_ORIGIN): ${new URL(foreign).origin}.`,
    )
  }
}

export function writeBlogFiles(
  publicDir: string,
  data: BlogBuildData,
  mediaOrigin: string,
  now = new Date(),
): void {
  const site = toSiteView(data.site)
  const pages = blogPages(data.site, data.categories, data.recipes)
  const write = (file: string, content: string) => writeFileSync(join(publicDir, file), content)

  if (site.origin) {
    write('sitemap.xml', sitemapXml(pages, site.origin))
  }
  write('robots.txt', robotsTxt(site.origin))
  write('build-info.json', buildInfoJson(data.site.nextPublishAt, now))
  write(
    'search-index.json',
    JSON.stringify(
      data.recipes.map((recipe) => toSearchEntry(data.details.get(recipe.slug) ?? never(recipe))),
    ),
  )

  const scriptHashes = new Set(
    htmlFiles(publicDir).flatMap((file) => inlineScriptHashes(readFileSync(file, 'utf8'))),
  )
  write(
    'staticwebapp.config.json',
    staticWebAppConfig(data.redirects, { scriptHashes: [...scriptHashes].sort(), mediaOrigin }),
  )
}

function never(recipe: { slug: string }): never {
  throw new Error(`The recipe ${recipe.slug} was not loaded.`)
}
