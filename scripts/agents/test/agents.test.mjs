// The shared instructions, the skills and their copy (docs/agents.md): npm run agents:test (CI, job "Agent rules").

import assert from 'node:assert/strict'
import { mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join } from 'node:path'
import { after, describe, it } from 'node:test'
import { fileURLToPath } from 'node:url'
import { COPY, SOURCE, compare, sync } from '../sync-skills.mjs'

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..', '..')
const read = (path) => readFileSync(join(root, path), 'utf8')

describe('instructions', () => {
  it('AGENTS.md fits in the smallest limit (Antigravity cuts a file at 24 000 bytes)', () => {
    assert.ok(Buffer.byteLength(read('AGENTS.md')) < 24_000)
  })
  it('CLAUDE.md starts with the import of AGENTS.md', () => {
    assert.equal(read('CLAUDE.md').split(/\r?\n/)[0], '@AGENTS.md')
  })
  it('Gemini CLI and aider are pointed to AGENTS.md', () => {
    assert.equal(JSON.parse(read('.gemini/settings.json')).context.fileName, 'AGENTS.md')
    assert.match(read('.aider.conf.yml'), /^read: AGENTS\.md$/m)
  })
  it('the root package.json has scripts only', () => {
    const manifest = JSON.parse(read('package.json'))
    for (const field of ['workspaces', 'dependencies', 'devDependencies', 'type']) {
      assert.equal(manifest[field], undefined, field)
    }
  })
})

describe('skills follow the Agent Skills standard', () => {
  const FIELDS = ['name', 'description', 'license', 'compatibility', 'metadata', 'allowed-tools']
  for (const skill of readdirSync(join(root, SOURCE))) {
    it(skill, () => {
      const [, frontmatter] = /^---\r?\n([\s\S]*?)\r?\n---\r?\n/.exec(read(`${SOURCE}/${skill}/SKILL.md`)) ?? []
      assert.ok(frontmatter, 'no frontmatter')
      const fields = new Map(
        [...frontmatter.matchAll(/^([\w-]+):[ \t]*(.*)$/gm)].map(([, key, value]) => [key, value.replace(/^"(.*)"$/, '$1')]),
      )
      const extra = [...fields.keys()].filter((key) => !FIELDS.includes(key))
      assert.deepEqual(extra, [], 'fields outside the standard (extensions of one tool)')
      assert.equal(fields.get('name'), skill, 'name must equal the directory name')
      assert.match(skill, /^[a-z0-9]+(-[a-z0-9]+)*$/)
      assert.ok(skill.length <= 64)
      const description = fields.get('description') ?? ''
      assert.ok(description.length >= 1 && description.length <= 1024, 'description: 1-1024 characters')
    })
  }
})

describe('agents:sync', () => {
  const temporary = mkdtempSync(join(tmpdir(), 'most-skills-'))
  after(() => rmSync(temporary, { recursive: true, force: true }))
  const write = (path, text) => {
    mkdirSync(dirname(join(temporary, path)), { recursive: true })
    writeFileSync(join(temporary, path), text)
  }

  it('the copy in the repository is identical to the source', () => assert.deepEqual(compare(root), []))
  it('refuses to empty the copy when there is no source', () => {
    assert.throws(() => sync(temporary), /refusing/)
  })
  it('finds and repairs missing, different and extra files', () => {
    write(`${SOURCE}/a/SKILL.md`, 'a')
    write(`${SOURCE}/b/scripts/run.mjs`, 'new')
    write(`${COPY}/b/scripts/run.mjs`, 'old')
    write(`${COPY}/c/SKILL.md`, 'c')
    assert.deepEqual(compare(temporary), [
      { file: 'a/SKILL.md', kind: 'missing' },
      { file: 'b/scripts/run.mjs', kind: 'different' },
      { file: 'c/SKILL.md', kind: 'extra' },
    ])
    sync(temporary)
    assert.deepEqual(compare(temporary), [])
    assert.equal(readFileSync(join(temporary, COPY, 'b/scripts/run.mjs'), 'utf8'), 'new')
  })
})
