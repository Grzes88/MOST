import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'
import { mostPath } from '../../../shared/routes/map'

interface StaticWebAppConfig {
  navigationFallback: { rewrite: string; exclude: string[] }
}

const config = JSON.parse(
  readFileSync(new URL('../../public/staticwebapp.config.json', import.meta.url), 'utf8'),
) as StaticWebAppConfig

/** Azure Static Web Apps exclude patterns: `*` matches anything, `{a,b}` one of the options. */
function excluded(path: string): boolean {
  return config.navigationFallback.exclude.some((pattern) => {
    const source = pattern
      .replace(/[.+^$()|[\]\\]/g, '\\$&')
      .replace(/\*/g, '.*')
      .replace(/\{([^}]+)\}/g, (_, options: string) => `(${options.split(',').join('|')})`)
    return new RegExp(`^${source}$`).test(path)
  })
}

describe('staticwebapp.config.json', () => {
  it('serves the SPA shell for every panel address, new and old', () => {
    expect(config.navigationFallback.rewrite).toBe('/index.html')
    const paths = [
      mostPath('auth.signIn'),
      mostPath('operator.userNew'),
      mostPath('content.recipe', { workspace: 'rondelek', recipe: 'zurek-na-zakwasie' }),
      mostPath('content.categories', { workspace: 'rondelek' }),
      '/w/0190f6a0-0000-7000-8000-000000000000/recipes',
      '/sign-in',
    ]
    for (const path of paths) {
      expect(excluded(path), path).toBe(false)
    }
    expect(excluded('/_nuxt/entry.js')).toBe(true)
    expect(excluded('/spa-loading.css')).toBe(true)
  })
})
