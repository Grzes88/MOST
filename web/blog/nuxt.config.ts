// The blog of a MOST workspace (spec 006c): every page prerendered by `nuxt generate` from the Delivery API, served
// as static files (Azure Static Web Apps). The reader's browser never calls the API. Conventions: docs/frontend.md,
// "Blog (web/blog)". Build settings come from environment variables (lib/delivery/env.ts); the data, the pages to
// prerender and the files next to them: modules/blog-build.ts.

import mostRoutesModule from '../shared/routes/module'

const UNUSED_PLUGINS =
  /@nuxt[\\/]ui[\\/]dist[\\/]runtime[\\/]plugins[\\/]colors|@nuxt[\\/]icon[\\/]dist[\\/]runtime[\\/]plugin|[\\/]ui-i18n\.mjs$/

export default defineNuxtConfig({
  compatibilityDate: '2026-12-01',
  ssr: true,

  // The route map and useMostLink (web/shared), routes of the "blog" group.
  extends: ['../shared'],

  modules: [
    '@nuxt/ui',
    '@nuxtjs/i18n',
    '@nuxt/eslint',
    '@nuxt/test-utils/module',
    [mostRoutesModule, { group: 'blog' }],
  ],

  css: ['~/assets/css/main.css'],

  app: {
    head: {
      htmlAttrs: { lang: 'pl' },
      viewport: 'width=device-width, initial-scale=1',
      link: [{ rel: 'icon', type: 'image/svg+xml', href: '/favicon.svg' }],
      meta: [{ name: 'theme-color', content: '#ffffff' }],
    },
  },

  // Nothing public: the build settings are read from the environment when used (lib/delivery/env.ts) and never
  // copied into the runtime config, so neither the pages nor the server bundle carry them.
  runtimeConfig: {},

  // Light only; no color-mode script, so nothing inline for the CSP to allow.
  ui: {
    colorMode: false,
    fonts: true,
  },

  // Self-hosted fonts, downloaded at build time (font-src 'self'); the cooking mode uses Bricolage Grotesque.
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

  // The blog draws its icons itself (<BlogIcon>, app/utils/icons.ts); Nuxt UI's icon module stays unused and never
  // asks the Iconify API.
  icon: {
    mode: 'svg',
    provider: 'none',
    clientBundle: { scan: false },
    fallbackToApi: false,
  },

  i18n: {
    strategy: 'no_prefix',
    defaultLocale: 'pl',
    detectBrowserLanguage: false,
    locales: [{ code: 'pl', language: 'pl-PL', name: 'Polski', file: 'pl.json' }],
    // Composition API only, no global components: less JavaScript in the reader's browser. (The message compiler
    // stays: @nuxtjs/i18n 10 sends the messages as JSON and compiles them in the browser.)
    bundle: {
      compositionOnly: true,
      fullInstall: false,
    },
  },

  features: {
    // Component styles in the CSS files, not in <style> elements of the HTML (style-src 'self').
    inlineStyles: false,
  },

  experimental: {
    // No inline <script type="importmap"> (script-src without 'unsafe-inline').
    entryImportMap: false,
  },

  nitro: {
    prerender: {
      // The pages come from the data (prerender:routes below), not from following links.
      crawlLinks: false,
      failOnError: true,
    },
  },

  hooks: {
    // The blog uses Nuxt UI only for Tailwind and the self-hosted fonts, no Nuxt UI component: its runtime plugins
    // (colors with an inline <style>, the locale of its components, the icon runtime) would only add JavaScript.
    'app:resolve'(app) {
      app.plugins = app.plugins.filter((plugin) => !UNUSED_PLUGINS.test(plugin.src))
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
