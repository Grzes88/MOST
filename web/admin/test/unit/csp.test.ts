import { createHash } from 'node:crypto'
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { describe, expect, it } from 'vitest'
// @ts-expect-error -- plain ES module without types, used by nuxt.config.ts
import { applyCspHashes, inlineScriptHashes } from '../../scripts/csp.mjs'

const sha = (text: string) => `'sha256-${createHash('sha256').update(text).digest('base64')}'`

describe('inlineScriptHashes', () => {
  it('hashes executable inline scripts only', () => {
    const config = 'window.__NUXT__={};window.__NUXT__.config={public:{apiBase:""}}'
    const html = [
      '<script type="module" src="/_nuxt/entry.js" crossorigin></script>',
      `<script>${config}</script>`,
      '<script type="application/json" id="__NUXT_DATA__">[1]</script>',
    ].join('')

    expect(inlineScriptHashes(html)).toEqual([sha(config)])
  })
})

describe('applyCspHashes', () => {
  it('replaces the placeholder in staticwebapp.config.json', () => {
    const dir = mkdtempSync(join(tmpdir(), 'most-csp-'))
    writeFileSync(join(dir, 'index.html'), '<script>a()</script>')
    writeFileSync(join(dir, '200.html'), '<script>a()</script>')
    writeFileSync(
      join(dir, 'staticwebapp.config.json'),
      JSON.stringify({ csp: "script-src 'self' __INLINE_SCRIPT_HASHES__" }),
    )

    applyCspHashes(dir)

    const written = JSON.parse(readFileSync(join(dir, 'staticwebapp.config.json'), 'utf8'))
    expect(written.csp).toBe(`script-src 'self' ${sha('a()')}`)
  })
})

describe('public/staticwebapp.config.json', () => {
  const config = JSON.parse(
    readFileSync(
      fileURLToPath(new URL('../../public/staticwebapp.config.json', import.meta.url)),
      'utf8',
    ),
  )
  const directives = new Map<string, string[]>(
    (config.globalHeaders['Content-Security-Policy'] as string)
      .split(';')
      .map((directive) => directive.trim().split(/\s+/))
      .map(([name, ...sources]) => [name!, sources]),
  )

  // Filled in by deploy.yml: the API origin (API_BASE_URL) and the media account origin (spec 005, from Azure).
  it('allows the API in connect-src and media images in img-src, through placeholders only', () => {
    expect(directives.get('connect-src')).toEqual(["'self'", '__API_ORIGIN__'])
    expect(directives.get('img-src')).toEqual(["'self'", 'data:', '__MEDIA_ORIGIN__'])
  })

  it('keeps scripts and styles without unsafe sources', () => {
    expect(directives.get('default-src')).toEqual(["'self'"])
    expect(directives.get('script-src')).toEqual(["'self'", '__INLINE_SCRIPT_HASHES__'])
    expect(directives.get('style-src')).toEqual(["'self'"])
  })
})
