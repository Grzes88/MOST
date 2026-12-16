// ESLint through @nuxt/eslint (generated .nuxt/eslint.config.mjs) + the i18n rules of the old panel + Prettier.
import vueI18n from '@intlify/eslint-plugin-vue-i18n'
import prettier from 'eslint-config-prettier'
import most from './eslint-rules/no-route-strings.mjs'
import withNuxt from './.nuxt/eslint.config.mjs'

export default withNuxt(
  {
    ignores: ['.nuxt/**', '.output/**', 'node_modules/**'],
  },
  ...vueI18n.configs.recommended,
  {
    settings: {
      'vue-i18n': {
        localeDir: [
          { pattern: './i18n/locales/*.json', localeKey: 'file' },
          { pattern: './layers/*/i18n/locales/*.json', localeKey: 'file' },
        ],
        messageSyntaxVersion: '^11.0.0',
      },
    },
    rules: {
      '@intlify/vue-i18n/no-raw-text': 'error',
      '@intlify/vue-i18n/no-missing-keys': 'error',
      '@intlify/vue-i18n/no-unused-keys': [
        'error',
        {
          src: '.',
          extensions: ['.ts', '.vue'],
          enableFix: false,
          // Menu labels and section headings are keys in the layers' app.config.ts (checked by the navigation test).
          ignores: [
            String.raw`/^workspace\.nav\./`,
            String.raw`/^members\.nav/`,
            String.raw`/^operator\.nav\./`,
            String.raw`/^recipes\.nav/`,
            String.raw`/^site\.nav/`,
          ],
        },
      ],
      '@intlify/vue-i18n/no-dynamic-keys': 'error',
      '@intlify/vue-i18n/valid-message-syntax': 'error',
    },
  },
  {
    // Addresses only from the route map (useMostLink); docs/frontend.md, "Strony i routing".
    files: ['app/**/*.{ts,vue}', 'layers/**/*.{ts,vue}'],
    // The old addresses the panel redirects: the only path strings besides the route map.
    ignores: ['app/utils/legacyRoutes.ts'],
    plugins: { most },
    rules: { 'most/no-route-strings': 'error' },
  },
  {
    files: ['**/*.vue'],
    rules: {
      // Page files are single words by Nuxt's routing (index.vue, members.vue, [workspaceId].vue).
      'vue/multi-word-component-names': 'off',
    },
  },
  prettier,
)
