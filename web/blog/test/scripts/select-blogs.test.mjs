// Tests of scripts/select-blogs.mjs (which blogs blog.yml builds) and of infra/blogs.json itself:
// node --test test/scripts (CI, job "Blog (Vue)").

import assert from 'node:assert/strict'
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { after, describe, it } from 'node:test'
import { fileURLToPath } from 'node:url'
import { fetchBuildInfo, isDue, loadBlogs, selectBlogs } from '../../scripts/select-blogs.mjs'

const blog = (slug, customDomainEnabled = true) => ({
  slug,
  domain: `${slug}.example.com`,
  staticWebApp: `swa-most-blog-${slug}`,
  tokenSecret: `SWA_TOKEN_${slug.toUpperCase()}`,
  customDomainEnabled,
})
const now = new Date('2026-12-20T08:00:00Z')
const slugs = (blogs) => blogs.map((item) => item.slug)

const directory = mkdtempSync(join(tmpdir(), 'select-blogs-'))
after(() => rmSync(directory, { recursive: true, force: true }))

function file(content) {
  const path = join(directory, 'blogs.json')
  writeFileSync(path, JSON.stringify(content))
  return path
}

describe('loadBlogs', () => {
  it('accepts infra/blogs.json of the repository', () => {
    const path = fileURLToPath(new URL('../../../../infra/blogs.json', import.meta.url))
    assert.ok(slugs(loadBlogs(path)).includes('rondelek'))
  })

  it('rejects invalid values', () => {
    for (const change of [
      { slug: 'Bad Slug' },
      { domain: 'https://a.example.com' },
      { staticWebApp: 'swa-most-panel' },
      { tokenSecret: 'MOST_BUILD_KEY' },
      { customDomainEnabled: 'yes' },
    ]) {
      assert.throws(() => loadBlogs(file([{ ...blog('a'), ...change }])), /blogs\[0\]/)
    }
    assert.throws(() => loadBlogs(file({})), /array/)
  })

  it('rejects repeated values', () => {
    assert.throws(() => loadBlogs(file([blog('a'), { ...blog('b'), domain: 'a.example.com' }])), {
      message: /domain "a.example.com" is repeated/,
    })
  })
})

describe('isDue', () => {
  it('is true from the planned time on', () => {
    assert.equal(isDue({ nextPublishAt: '2026-12-20T09:00:00+01:00' }, now), true)
    assert.equal(isDue({ nextPublishAt: '2026-12-20T08:00:01Z' }, now), false)
  })

  it('is false without a valid time', () => {
    for (const info of [null, {}, { nextPublishAt: null }, { nextPublishAt: 'soon' }]) {
      assert.equal(isDue(info, now), false)
    }
  })
})

describe('fetchBuildInfo', () => {
  it('reads the file from the blog domain and rejects an error status', async () => {
    const asked = []
    const answer = (status) => async (url) => {
      asked.push(url)
      return new Response('{"nextPublishAt":null}', { status })
    }
    assert.deepEqual(await fetchBuildInfo('a.example.com', answer(200)), { nextPublishAt: null })
    assert.deepEqual(asked, ['https://a.example.com/build-info.json'])
    await assert.rejects(fetchBuildInfo('a.example.com', answer(404)), /HTTP 404/)
  })
})

describe('selectBlogs', () => {
  const blogs = [blog('a'), blog('b'), blog('new', false)]
  const neverAsked = () => assert.fail('build-info.json must not be read')

  it('dispatch builds only the requested workspace, also before its domain is enabled', async () => {
    for (const workspace of ['b', 'new']) {
      const selected = await selectBlogs({
        mode: 'dispatch',
        workspace,
        blogs,
        getBuildInfo: neverAsked,
      })
      assert.deepEqual(slugs(selected), [workspace])
    }
  })

  it('dispatch of a workspace without a blog builds nothing and does not print the input', async () => {
    const lines = []
    const selected = await selectBlogs({
      mode: 'dispatch',
      workspace: 'other',
      blogs,
      log: (line) => lines.push(line),
    })
    assert.deepEqual(selected, [])
    assert.equal(lines.length, 1)
    assert.doesNotMatch(lines[0], /other/)
  })

  it('nightly builds every live blog', async () => {
    const selected = await selectBlogs({ mode: 'nightly', blogs, getBuildInfo: neverAsked })
    assert.deepEqual(slugs(selected), ['a', 'b'])
  })

  it('scheduled builds only live blogs with a due recipe', async () => {
    const asked = []
    const getBuildInfo = async (domain) => {
      asked.push(domain)
      return { nextPublishAt: domain.startsWith('a.') ? '2026-12-20T07:59:00Z' : null }
    }
    assert.deepEqual(slugs(await selectBlogs({ mode: 'scheduled', blogs, now, getBuildInfo })), [
      'a',
    ])
    assert.deepEqual(asked, ['a.example.com', 'b.example.com'])
  })

  it('an unreachable blog is skipped with a warning, the others are checked', async () => {
    const lines = []
    const getBuildInfo = async (domain) => {
      if (domain.startsWith('a.')) throw new Error('down')
      return { nextPublishAt: '2026-12-20T07:00:00Z' }
    }
    const selected = await selectBlogs({
      mode: 'scheduled',
      blogs,
      now,
      getBuildInfo,
      log: (line) => lines.push(line),
    })
    assert.deepEqual(slugs(selected), ['b'])
    assert.match(lines.join('\n'), /::warning::.*a\.example\.com/)
  })

  it('rejects an unknown mode', async () => {
    await assert.rejects(selectBlogs({ mode: 'push', blogs }), /MODE/)
  })
})
