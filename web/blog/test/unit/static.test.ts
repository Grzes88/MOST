import { mkdtempSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'
import { loadBuildData } from '~~/lib/build/data'
import {
  accentCss,
  assertImageOrigins,
  inlineScriptHashes,
  writeBlogFiles,
} from '~~/lib/build/output'
import {
  contentSecurityPolicy,
  robotsTxt,
  sitemapXml,
  staticWebAppConfig,
} from '~~/lib/blog/static'
import { fixtureClient } from './support'

describe('files next to the pages', () => {
  it('robots.txt allows everything and points to the sitemap', () => {
    expect(robotsTxt('https://blog.example')).toBe(
      'User-agent: *\nAllow: /\n\nSitemap: https://blog.example/sitemap.xml\n',
    )
    expect(robotsTxt(null)).toBe('User-agent: *\nAllow: /\n')
  })

  it('sitemap.xml lists indexed pages with lastmod', () => {
    const xml = sitemapXml(
      [
        { path: '/', lastmod: '2026-12-13T09:30:00+00:00', indexed: true },
        { path: '/przepisy/strona/2', lastmod: null, indexed: true },
        { path: '/szukaj', lastmod: null, indexed: false },
      ],
      'https://blog.example',
    )
    expect(xml).toContain(
      '<url><loc>https://blog.example/</loc><lastmod>2026-12-13</lastmod></url>',
    )
    expect(xml).toContain('<loc>https://blog.example/przepisy/strona/2</loc>')
    expect(xml).not.toContain('szukaj')
  })

  it('CSP: no unsafe-inline, images only from the blog and the media origin', () => {
    const csp = contentSecurityPolicy({
      scriptHashes: ["'sha256-abc='"],
      mediaOrigin: 'https://media.blog.example',
    })
    expect(csp).toContain("script-src 'self' 'sha256-abc='")
    expect(csp).toContain("img-src 'self' https://media.blog.example;")
    expect(csp).toContain("style-src 'self';")
    expect(csp).not.toContain('unsafe')
    expect(csp).not.toContain('*')
  })

  it('staticwebapp.config.json: 301 from old slugs, 404 page, cache', () => {
    const config = JSON.parse(
      staticWebAppConfig([{ from: 'zurek', to: 'zurek-staropolski' }], {
        scriptHashes: [],
        mediaOrigin: 'https://media.blog.example',
      }),
    )
    expect(config.routes[0]).toEqual({
      route: '/przepisy/zurek',
      redirect: '/przepisy/zurek-staropolski',
      statusCode: 301,
    })
    expect(config.responseOverrides['404']).toEqual({ rewrite: '/404.html', statusCode: 404 })
    expect(
      config.routes.find((route: { route: string }) => route.route === '/_nuxt/*').headers[
        'Cache-Control'
      ],
    ).toContain('immutable')
  })

  it('hashes only executable inline scripts', () => {
    const hashes = inlineScriptHashes(
      '<script>window.a=1</script><script type="application/json">{}</script>' +
        '<script type="application/ld+json">{}</script><script type="module" src="/_nuxt/a.js"></script>',
    )
    expect(hashes).toHaveLength(1)
    expect(hashes[0]).toMatch(/^'sha256-[A-Za-z0-9+/]+=*'$/)
  })

  it('accepts only a #rrggbb accent color', () => {
    expect(accentCss('#C2410C')).toBe(':root {\n  --color-accent: #c2410c;\n}\n')
    expect(() => accentCss('red;} body{display:none')).toThrow()
  })

  it('refuses images from another origin than the configured one', async () => {
    const data = await loadBuildData(fixtureClient())
    expect(() => assertImageOrigins(data, 'https://media.blog.example')).not.toThrow()
    expect(() => assertImageOrigins(data, 'https://stmedia.example')).toThrow(/media origin/)
  })

  it('writes all files into the output', async () => {
    const dir = mkdtempSync(join(tmpdir(), 'blog-output-'))
    mkdirSync(join(dir, 'przepisy'))
    writeFileSync(join(dir, 'przepisy', 'index.html'), '<script>window.__NUXT__={}</script>')
    writeBlogFiles(
      dir,
      await loadBuildData(fixtureClient()),
      'https://media.blog.example',
      new Date('2026-12-14T00:00:00Z'),
    )
    const config = JSON.parse(readFileSync(join(dir, 'staticwebapp.config.json'), 'utf8'))
    expect(config.globalHeaders['Content-Security-Policy']).toMatch(/script-src 'self' 'sha256-/)
    const index = JSON.parse(readFileSync(join(dir, 'search-index.json'), 'utf8'))
    expect(index).toHaveLength(9)
    expect(index[0].text).toContain('kielbasy')
    expect(JSON.parse(readFileSync(join(dir, 'build-info.json'), 'utf8'))).toEqual({
      nextPublishAt: null,
      builtAt: '2026-12-14T00:00:00.000Z',
    })
    expect(readFileSync(join(dir, 'sitemap.xml'), 'utf8')).toContain(
      'https://blog.example/tagi/na-zakwasie',
    )
  })
})
