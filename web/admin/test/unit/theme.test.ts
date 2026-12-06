import { readFileSync } from 'node:fs'
import { describe, expect, it, vi } from 'vitest'

describe('theme colors', () => {
  it('main.css defines every Nuxt UI color of app.config.ts (the runtime colors plugin is removed)', async () => {
    vi.stubGlobal('defineAppConfig', (config: unknown) => config)
    const { default: appConfig } = await import('~/app.config')
    const css = readFileSync(new URL('../../app/assets/css/main.css', import.meta.url), 'utf8')

    for (const [semantic, palette] of Object.entries(appConfig.ui.colors)) {
      for (const shade of [50, 100, 200, 300, 400, 500, 600, 700, 800, 900, 950]) {
        expect(css).toContain(`--ui-color-${semantic}-${shade}: var(--color-${palette}-${shade});`)
        expect(css).toContain(`--color-${palette}-${shade}:`)
      }
    }
    vi.unstubAllGlobals()
  })
})
