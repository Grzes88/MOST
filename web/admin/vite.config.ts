/// <reference types="vitest/config" />
import { fileURLToPath, URL } from 'node:url'
import { defineConfig, loadEnv } from 'vite'
import vue from '@vitejs/plugin-vue'

const root = fileURLToPath(new URL('.', import.meta.url))

// Matches the HTTP address in src/Most.Api/Properties/launchSettings.json.
const defaultApiUrl = 'http://localhost:5080'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, root)
  const apiUrl = env.VITE_API_URL || defaultApiUrl

  return {
    plugins: [vue()],
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
    },
    test: {
      // Logic only (no DOM): browser APIs are replaced by fakes in the tests.
      environment: 'node',
      include: ['src/**/*.test.ts'],
    },
    server: {
      port: 5173,
      proxy: {
        '/api': apiUrl,
      },
    },
  }
})
