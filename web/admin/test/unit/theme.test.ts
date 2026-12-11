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

describe('sidebar letter square (AppSidebarBrand)', () => {
  const css = readFileSync(new URL('../../app/assets/css/main.css', import.meta.url), 'utf8')
  const token = (name: string): string => {
    const value = new RegExp(`--color-${name}:\\s*(#[0-9a-f]{6});`, 'i').exec(css)?.[1]
    if (!value) throw new Error(`--color-${name} not found`)
    return value
  }
  const luminance = (hex: string): number => {
    const [r, g, b] = [1, 3, 5].map((i) => {
      const c = parseInt(hex.slice(i, i + 2), 16) / 255
      return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4
    }) as [number, number, number]
    return 0.2126 * r + 0.7152 * g + 0.0722 * b
  }
  const contrast = (a: string, b: string): number => {
    const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x) as [number, number]
    return (light + 0.05) / (dark + 0.05)
  }

  it('keeps the letter readable and the square distinct on both dark sidebars', () => {
    const square = token('operator-accent')
    // The letter (text-sidebar on bg-operator-accent): text, at least 4.5:1.
    expect(contrast(token('sidebar'), square)).toBeGreaterThanOrEqual(4.5)
    // The square against the sidebars: a graphical object, at least 3:1.
    expect(contrast(square, token('sidebar'))).toBeGreaterThanOrEqual(3)
    expect(contrast(square, token('operator'))).toBeGreaterThanOrEqual(3)
    // Why not the primary color: too close to the sidebar.
    expect(contrast(token('most-500'), token('sidebar'))).toBeLessThan(3)
  })
})
