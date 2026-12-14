// ESLint through @nuxt/eslint (generated .nuxt/eslint.config.mjs) + the i18n rules of the panel + Prettier.
// The route rule is the panel's (web/admin/eslint-rules): addresses only from the route map.
import vueI18n from '@intlify/eslint-plugin-vue-i18n'
import prettier from 'eslint-config-prettier'
import most from '../admin/eslint-rules/no-route-strings.mjs'
import withNuxt from './.nuxt/eslint.config.mjs'

export default withNuxt(
  {
    ignores: ['.nuxt/**', '.output/**', 'node_modules/**', 'app/utils/icons.ts'],
  },
  ...vueI18n.configs.recommended,
  {
    settings: {
      'vue-i18n': {
        localeDir: [{ pattern: './i18n/locales/*.json', localeKey: 'file' }],
        messageSyntaxVersion: '^11.0.0',
      },
    },
    rules: {
      '@intlify/vue-i18n/no-raw-text': 'error',
      '@intlify/vue-i18n/no-missing-keys': 'error',
      '@intlify/vue-i18n/no-unused-keys': [
        'error',
        { src: '.', extensions: ['.ts', '.vue'], enableFix: false },
      ],
      '@intlify/vue-i18n/no-dynamic-keys': 'error',
      '@intlify/vue-i18n/valid-message-syntax': 'error',
    },
  },
  {
    files: ['app/**/*.{ts,vue}', 'lib/**/*.ts'],
    plugins: { most },
    rules: { 'most/no-route-strings': 'error' },
  },
  {
    files: ['**/*.vue'],
    rules: {
      'vue/multi-word-component-names': 'off',
    },
  },
  prettier,
)
