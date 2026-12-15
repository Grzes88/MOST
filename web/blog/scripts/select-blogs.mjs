// Chooses the blogs that one run of .github/workflows/blog.yml builds (spec 006, "Kiedy blog się przebudowuje"):
//   dispatch   the workspace given by the API or by hand (WORKSPACE); one without a blog here builds nothing
//   scheduled  blogs whose planned recipe is due: nextPublishAt of https://<domain>/build-info.json (the API stays asleep)
//   nightly    every blog, a safety net
// Scheduled and nightly runs take only blogs with "customDomainEnabled" (live ones): before that the address does not
// work and the secrets may not exist yet (docs/deploy.md, step 19).
// Input: environment variables MODE, WORKSPACE, BLOGS_FILE. Output: "blogs=<JSON array>" for $GITHUB_OUTPUT.
import { appendFileSync, readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { resolve } from 'node:path'

const DEFAULT_FILE = fileURLToPath(new URL('../../../infra/blogs.json', import.meta.url))

const FIELDS = {
  slug: /^[a-z0-9]+(-[a-z0-9]+)*$/,
  domain: /^[a-z0-9-]+(\.[a-z0-9-]+)+$/,
  staticWebApp: /^swa-most-blog-[a-z0-9-]+$/,
  // The workflow looks the secret up by this name, so it can name nothing but a blog deployment token.
  tokenSecret: /^SWA_TOKEN_[A-Z0-9_]+$/,
}

/** Reads infra/blogs.json. Throws on an invalid or repeated value. */
export function loadBlogs(path) {
  const blogs = JSON.parse(readFileSync(path, 'utf8'))
  if (!Array.isArray(blogs)) throw new Error(`${path}: an array of blogs is expected.`)
  for (const [field, pattern] of Object.entries(FIELDS)) {
    const seen = new Set()
    blogs.forEach((blog, index) => {
      const value = blog?.[field]
      if (typeof value !== 'string' || !pattern.test(value)) {
        throw new Error(`${path}: blogs[${index}].${field} is invalid.`)
      }
      if (seen.has(value)) throw new Error(`${path}: ${field} "${value}" is repeated.`)
      seen.add(value)
    })
  }
  blogs.forEach((blog, index) => {
    if (typeof blog.customDomainEnabled !== 'boolean') {
      throw new Error(`${path}: blogs[${index}].customDomainEnabled must be true or false.`)
    }
  })
  return blogs
}

/** True when the planned recipe of the last build should already be on the blog. */
export function isDue(buildInfo, now) {
  if (typeof buildInfo?.nextPublishAt !== 'string') return false
  const time = Date.parse(buildInfo.nextPublishAt)
  return !Number.isNaN(time) && now.getTime() >= time
}

/** build-info.json of the deployed blog. */
export async function fetchBuildInfo(domain, fetchImpl = fetch) {
  const response = await fetchImpl(`https://${domain}/build-info.json`, {
    headers: { 'Cache-Control': 'no-cache' },
    signal: AbortSignal.timeout(20_000),
  })
  if (!response.ok) throw new Error(`HTTP ${response.status}`)
  return response.json()
}

export async function selectBlogs({
  mode,
  workspace,
  blogs,
  now = new Date(),
  getBuildInfo = fetchBuildInfo,
  log = console.log,
}) {
  if (mode === 'dispatch') {
    const selected = blogs.filter((blog) => blog.slug === workspace)
    if (selected.length === 0) {
      log('::notice::The requested workspace has no blog in infra/blogs.json; nothing to build.')
    }
    return selected
  }

  const live = blogs.filter((blog) => blog.customDomainEnabled)
  if (mode === 'nightly') return live
  if (mode !== 'scheduled') throw new Error('MODE must be dispatch, scheduled or nightly.')

  const due = []
  for (const blog of live) {
    try {
      if (isDue(await getBuildInfo(blog.domain), now)) due.push(blog)
    } catch {
      // One unreachable blog must not stop the others; the nightly build repairs it.
      log(
        `::warning::build-info.json of ${blog.domain} could not be read; skipped until the next run.`,
      )
    }
  }
  return due
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const selected = await selectBlogs({
    mode: process.env.MODE,
    workspace: process.env.WORKSPACE,
    blogs: loadBlogs(process.env.BLOGS_FILE || DEFAULT_FILE),
  })
  console.log(`Blogs to build: ${selected.map((blog) => blog.slug).join(', ') || 'none'}.`)
  const matrix = selected.map(({ slug, domain, tokenSecret }) => ({ slug, domain, tokenSecret }))
  const line = `blogs=${JSON.stringify(matrix)}\n`
  if (process.env.GITHUB_OUTPUT) appendFileSync(process.env.GITHUB_OUTPUT, line)
  else process.stdout.write(line)
}
