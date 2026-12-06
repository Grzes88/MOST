// CSP of the generated panel (public/staticwebapp.config.json): the SPA shell has one inline script, Nuxt's
// runtime config (window.__NUXT__.config, with the API address and the build id). Its sha256 hash replaces
// __INLINE_SCRIPT_HASHES__ after `nuxt generate`, so script-src needs no 'unsafe-inline'. Called from nuxt.config.ts.
import { createHash } from 'node:crypto'
import { existsSync, readFileSync, readdirSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

export const HASHES_PLACEHOLDER = '__INLINE_SCRIPT_HASHES__'

const INLINE_SCRIPT = /<script(\s[^>]*)?>([\s\S]*?)<\/script>/gi
/** Script types the browser does not execute, so the CSP does not apply to them. */
const DATA_TYPES = /\btype\s*=\s*["']?(application\/json|application\/ld\+json|text\/template)/i

/** 'sha256-…' sources for every executable inline script of an HTML document. */
export function inlineScriptHashes(html) {
  const hashes = []
  for (const [, attributes = '', body] of html.matchAll(INLINE_SCRIPT)) {
    if (/\ssrc\s*=/i.test(attributes) || DATA_TYPES.test(attributes) || body.length === 0) {
      continue
    }
    hashes.push(`'sha256-${createHash('sha256').update(body, 'utf8').digest('base64')}'`)
  }
  return hashes
}

/** Puts the hashes of all generated HTML files into staticwebapp.config.json in the output directory. */
export function applyCspHashes(publicDir) {
  const configPath = join(publicDir, 'staticwebapp.config.json')
  if (!existsSync(configPath)) {
    return null
  }
  const hashes = new Set(
    readdirSync(publicDir)
      .filter((file) => file.endsWith('.html'))
      .flatMap((file) => inlineScriptHashes(readFileSync(join(publicDir, file), 'utf8'))),
  )
  const config = readFileSync(configPath, 'utf8')
  if (!config.includes(HASHES_PLACEHOLDER)) {
    return null
  }
  writeFileSync(configPath, config.replaceAll(HASHES_PLACEHOLDER, [...hashes].join(' ')))
  return [...hashes]
}
