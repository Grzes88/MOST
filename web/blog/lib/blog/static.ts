// Files written next to the generated pages (spec 006 "SEO", "Kiedy blog się przebudowuje"): sitemap.xml,
// robots.txt, build-info.json and staticwebapp.config.json (Azure Static Web Apps: 301 from old slugs, 404,
// security and cache headers, CSP). Pure functions; the build (nuxt.config.ts) writes their results.
import { mostPath } from '../../../shared/routes/map'
import type { DeliveryRedirect } from '../delivery/types'
import type { BlogPage } from './pages'

const xmlEscape = (value: string) =>
  value.replace(
    /[<>&'"]/g,
    (char) =>
      ({ '<': '&lt;', '>': '&gt;', '&': '&amp;', "'": '&apos;', '"': '&quot;' })[char] as string,
  )

/** sitemap.xml of the indexed pages; needs the blog's origin (addresses there are absolute). */
export function sitemapXml(pages: BlogPage[], origin: string): string {
  const urls = pages
    .filter((page) => page.indexed)
    .map((page) => {
      const lastmod = page.lastmod ? `<lastmod>${page.lastmod.slice(0, 10)}</lastmod>` : ''
      return `<url><loc>${xmlEscape(new URL(page.path, origin).href)}</loc>${lastmod}</url>`
    })
  return (
    '<?xml version="1.0" encoding="UTF-8"?>\n' +
    '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n' +
    urls.join('\n') +
    '\n</urlset>\n'
  )
}

/** Every crawler may read everything; the sitemap address only when the blog has a domain. */
export function robotsTxt(origin: string | null): string {
  const lines = ['User-agent: *', 'Allow: /']
  if (origin) lines.push('', `Sitemap: ${origin}/sitemap.xml`)
  return lines.join('\n') + '\n'
}

/** Read by the scheduled check of blog.yml (006d): rebuild when a planned recipe is due. */
export function buildInfoJson(nextPublishAt: string | null, builtAt: Date): string {
  return JSON.stringify({ nextPublishAt, builtAt: builtAt.toISOString() }) + '\n'
}

export interface CspSources {
  /** 'sha256-…' sources of the executable inline scripts of the generated pages. */
  scriptHashes: string[]
  /** Origin of the MOST images (from the build configuration). */
  mediaOrigin: string
}

export function contentSecurityPolicy({ scriptHashes, mediaOrigin }: CspSources): string {
  return [
    "default-src 'self'",
    ["script-src 'self'", ...scriptHashes].join(' '),
    "style-src 'self'",
    `img-src 'self' ${mediaOrigin}`,
    "font-src 'self'",
    "connect-src 'self'",
    "manifest-src 'self'",
    "media-src 'none'",
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
    'upgrade-insecure-requests',
  ].join('; ')
}

// HTML is revalidated on every visit (a new build replaces the _nuxt files it points to); assets are immutable.
const HTML_CACHE = 'no-cache'
const ASSET_CACHE = 'public, max-age=31536000, immutable'

export function staticWebAppConfig(redirects: DeliveryRedirect[], csp: CspSources): string {
  const config = {
    trailingSlash: 'never',
    routes: [
      ...redirects.map((redirect) => ({
        route: mostPath('blog.recipe', { slug: redirect.from }),
        redirect: mostPath('blog.recipe', { slug: redirect.to }),
        statusCode: 301,
      })),
      { route: '/_nuxt/*', headers: { 'Cache-Control': ASSET_CACHE } },
      { route: '/*', headers: { 'Cache-Control': HTML_CACHE } },
    ],
    responseOverrides: {
      404: { rewrite: '/404.html', statusCode: 404 },
    },
    globalHeaders: {
      'Content-Security-Policy': contentSecurityPolicy(csp),
      'X-Content-Type-Options': 'nosniff',
      'Referrer-Policy': 'strict-origin-when-cross-origin',
      'Permissions-Policy': 'camera=(), microphone=(), geolocation=(), payment=(), usb=()',
      'Cross-Origin-Opener-Policy': 'same-origin',
      'Strict-Transport-Security': 'max-age=31536000; includeSubDomains',
    },
    mimeTypes: { '.json': 'application/json', '.xml': 'application/xml' },
  }
  return JSON.stringify(config, null, 2) + '\n'
}
