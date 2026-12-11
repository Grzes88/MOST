import { readFileSync } from 'node:fs'
import { RuleTester } from 'eslint'
import tsParser from '@typescript-eslint/parser'
import vueParser from 'vue-eslint-parser'
import { describe, expect, it } from 'vitest'
import { isRouteString, noRouteStrings } from '../../eslint-rules/no-route-strings.mjs'

// RuleTester makes its own describe/it blocks: Vitest's.
RuleTester.describe = describe
RuleTester.it = it
RuleTester.itOnly = it.only

const tester = new RuleTester({
  languageOptions: {
    parser: vueParser,
    parserOptions: { parser: tsParser, sourceType: 'module', ecmaVersion: 'latest' },
  },
})
const routeString = [{ messageId: 'routeString' }]

describe('most/no-route-strings', () => {
  it('recognises hand-made panel paths and lets the allowed strings through', () => {
    for (const path of [
      '/w/',
      '/sign-in',
      '/operator/users',
      '/:workspace',
      '/rondelek/przepisy',
    ]) {
      expect(isRouteString(path), path).toBe(true)
    }
    for (const allowed of [
      '/',
      '/api/health',
      '/_nuxt/x.js',
      '/favicon.svg',
      '/spa-loading.css',
      '//',
      'w/1',
      '~/utils',
    ]) {
      expect(isRouteString(allowed), allowed).toBe(false)
    }
  })

  it('is on for the panel code (eslint.config.mjs)', () => {
    const config = readFileSync(new URL('../../eslint.config.mjs', import.meta.url), 'utf8')
    expect(config).toContain("'most/no-route-strings': 'error'")
  })

  tester.run('reports paths in scripts and templates', noRouteStrings, {
    valid: [
      { code: "navigateTo(useMostLink('auth.forbidden'))", filename: 'a.ts' },
      { code: "fetch('/api/account/me')", filename: 'a.ts' },
      { code: "const start = '/'", filename: 'a.ts' },
      { code: "const icon = '/favicon.svg'", filename: 'a.ts' },
      {
        code: `<template><NuxtLink :to="useMostLink('home')" /><img src="/logo.svg" /></template>`,
        filename: 'a.vue',
      },
    ],
    invalid: [
      { code: "navigateTo('/forbidden')", filename: 'a.ts', errors: routeString },
      { code: 'navigateTo(`/w/${id}`)', filename: 'a.ts', errors: routeString },
      {
        code: "const menu = { to: '/w/:workspaceId/recipes' }",
        filename: 'a.ts',
        errors: routeString,
      },
      {
        code: '<template><NuxtLink to="/operator/users" /></template>',
        filename: 'a.vue',
        errors: routeString,
      },
      {
        code: '<template><UButton :to="`/w/${id}/recipes`" /></template>',
        filename: 'a.vue',
        errors: routeString,
      },
    ],
  })
})
