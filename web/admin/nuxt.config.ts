// The MOST panel: a single-page app (no server rendering) generated as static files for Azure Static Web Apps.
// Conventions: docs/frontend.md. Modules of MOST live in layers/<module> and register themselves.

import mostRoutesModule from '../shared/routes/module'
import { LEGACY_ROUTE_NAME, legacyPaths } from './app/utils/legacyRoutes'
import { applyCspHashes } from './scripts/csp.mjs'

// Matches the HTTP address in src/Most.Api/Properties/launchSettings.json.
const devApiUrl = process.env.MOST_DEV_API_URL || 'http://localhost:5080'

export default defineNuxtConfig({
  compatibilityDate: '2026-12-01',
  ssr: false,

  // The route map and useMostLink (web/shared): Polish addresses by route name; docs/frontend.md, "Strony i routing".
  extends: ['../shared'],

  modules: [
    '@nuxt/ui',
    '@nuxtjs/i18n',
    '@pinia/nuxt',
    '@nuxt/eslint',
    '@nuxt/test-utils/module',
    [mostRoutesModule, { group: 'panel', legacy: { name: LEGACY_ROUTE_NAME, paths: legacyPaths } }],
  ],

  css: ['~/assets/css/main.css'],

  app: {
    head: {
      title: 'MOST',
      htmlAttrs: { lang: 'pl' },
      // Zoom stays allowed (no maximum-scale / user-scalable); phones get 16 px fields instead (app.config.ts).
      viewport: 'width=device-width, initial-scale=1',
      meta: [{ name: 'robots', content: 'noindex, nofollow' }],
    },
  },

  // NUXT_PUBLIC_API_BASE at build time, e.g. https://api.goodpages.eu (deploy.yml, API_BASE_URL).
  // Empty: relative /api/... paths, proxied to the local API by the dev server.
  runtimeConfig: {
    public: {
      apiBase: '',
    },
  },

  // The panel is light only (mock-ups); no color-mode script, so nothing inline for the CSP to allow.
  ui: {
    colorMode: false,
    theme: {
      colors: ['primary', 'secondary', 'success', 'info', 'warning', 'error', 'neutral'],
    },
  },

  // Fonts are downloaded at build time and served from the panel's own origin (font-src 'self').
  fonts: {
    defaults: {
      weights: [400, 500, 600, 700],
      styles: ['normal'],
      subsets: ['latin', 'latin-ext'],
    },
    families: [
      { name: 'Inter', provider: 'google', global: true },
      { name: 'Bricolage Grotesque', provider: 'google', global: true },
    ],
  },

  // Icons are bundled from @iconify-json/lucide; never fetched from the Iconify API at runtime (connect-src).
  // SVG mode: the default CSS mode injects an inline <style> per icon at runtime, which style-src 'self' blocks.
  icon: {
    mode: 'svg',
    provider: 'none',
    clientBundle: {
      scan: true,
      includeCustomCollections: true,
    },
    fallbackToApi: false,
  },

  i18n: {
    strategy: 'no_prefix',
    defaultLocale: 'pl',
    // The language is chosen by plugins/locale.client.ts (profile → saved choice → browser → English).
    detectBrowserLanguage: false,
    locales: [
      { code: 'pl', language: 'pl-PL', name: 'Polski', file: 'pl.json' },
      { code: 'en', language: 'en-GB', name: 'English', file: 'en.json' },
    ],
  },

  vite: {
    server: {
      proxy: {
        '/api': { target: devApiUrl, changeOrigin: false },
      },
    },
  },

  nitro: {
    prerender: {
      // Only the SPA shell (index.html, 200.html, 404.html); every route is rendered in the browser.
      crawlLinks: false,
      routes: ['/'],
    },
  },

  // No inline <script type="importmap"> in the shell (CSP script-src without 'unsafe-inline').
  experimental: {
    entryImportMap: false,
  },

  hooks: {
    'prerender:routes'({ routes }) {
      routes.clear()
    },
    // The Nuxt UI colors plugin injects an inline <style> at runtime; the CSP allows none, so the same variables
    // are written statically in main.css (checked by test/unit/theme.test.ts).
    'app:resolve'(app) {
      app.plugins = app.plugins.filter(
        (plugin) => !/@nuxt[\\/]ui[\\/]dist[\\/]runtime[\\/]plugins[\\/]colors/.test(plugin.src),
      )
    },
    // After `nuxt generate`: hashes of the inline config script into the CSP of staticwebapp.config.json.
    'nitro:init'(nitro) {
      nitro.hooks.hook('close', () => {
        if (nitro.options.static) {
          applyCspHashes(nitro.options.output.publicDir)
        }
      })
    },
  },

  typescript: {
    strict: true,
    tsConfig: {
      compilerOptions: {
        noUncheckedIndexedAccess: true,
        noImplicitOverride: true,
        noFallthroughCasesInSwitch: true,
      },
    },
  },
})
