// Tests of the PostToolUse formatter: which files it formats and where it runs Prettier.

import assert from 'node:assert/strict'
import { join, resolve } from 'node:path'
import { describe, it } from 'node:test'
import { formatTarget } from '../format-web.mjs'

const project = resolve('/', 'repo')

describe('formatTarget', () => {
  it('formats a Vue file of the panel in web/admin', () => {
    const file = join(project, 'web', 'admin', 'app', 'pages', 'index.vue')
    assert.deepEqual(formatTarget(project, file, project), { appDir: join(project, 'web', 'admin'), file })
  })
  it('formats web/shared in web/shared (its own .prettierrc.json)', () => {
    const file = join(project, 'web', 'shared', 'routes', 'map.ts')
    assert.equal(formatTarget(project, file, project)?.appDir, join(project, 'web', 'shared'))
  })
  it('resolves a path relative to cwd', () => {
    const target = formatTarget(project, 'app/app.vue', join(project, 'web', 'admin'))
    assert.equal(target?.file, join(project, 'web', 'admin', 'app', 'app.vue'))
  })
  for (const [label, path] of [
    ['C# files', join(project, 'src', 'Most.Api', 'Program.cs')],
    ['files outside web/', join(project, 'docs', 'frontend.md')],
    ['unknown extensions', join(project, 'web', 'admin', 'public', 'logo.png')],
    ['node_modules', join(project, 'web', 'admin', 'node_modules', 'x', 'index.js')],
    ['build output', join(project, 'web', 'admin', '.output', 'public', 'index.html')],
    ['files outside the project', join('/', 'other', 'web', 'admin', 'a.ts')],
  ]) {
    it(`skips ${label}`, () => assert.equal(formatTarget(project, path, project), null))
  }
  it('skips a missing path', () => assert.equal(formatTarget(project, undefined, project), null))
})
