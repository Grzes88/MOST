// Screenshots of a panel page from the built panel (npm run generate), for the UI Definition of Done (CLAUDE.md):
// 390 px and 1440 px into docs/screenshots/<spec>/, and a check that nothing scrolls sideways at 360 px.
// Skill: .claude/skills/zrzuty/SKILL.md.
//
//   npm run generate
//   npm run screenshots -- --spec 006b --route site.settings --param workspace=rondelek [--name blog-settings] [--end]
//
// Serves .output/public itself (SPA fallback like staticwebapp.config.json, /api forwarded to the local API at
// MOST_DEV_API_URL, default http://localhost:5080), so the build needs no API address. The browser is the system's
// Edge (or Chrome) through playwright-core; no Playwright browsers are downloaded. Signs in through the panel's
// sign-in page with MOST_SCREENSHOT_EMAIL and MOST_SCREENSHOT_PASSWORD (a local account); they are never printed.

import { createReadStream, existsSync, mkdirSync, statSync } from 'node:fs'
import { createServer, request as httpRequest } from 'node:http'
import { request as httpsRequest } from 'node:https'
import { dirname, extname, join, normalize, resolve, sep } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'

const REQUIRED_NODE_MAJOR = 24
const WIDTHS = [390, 1440]
const OVERFLOW_WIDTH = 360
const HEIGHTS = { 360: 780, 390: 844, 1440: 900 }
const LOCAL_HOSTS = new Set(['localhost', '127.0.0.1', '[::1]'])

const scriptDir = dirname(fileURLToPath(import.meta.url))
const appDir = resolve(scriptDir, '..')
const repoDir = resolve(appDir, '..', '..')
const publicDir = join(appDir, '.output', 'public')

const secrets = [process.env.MOST_SCREENSHOT_EMAIL, process.env.MOST_SCREENSHOT_PASSWORD].filter(
  (value) => typeof value === 'string' && value.length > 0,
)

/** Removes the sign-in e-mail and password from any text before it is printed. */
function redact(text) {
  let result = String(text)
  for (const secret of secrets) {
    result = result.split(secret).join('***')
    result = result.split(encodeURIComponent(secret)).join('***')
  }
  return result
}

function fail(message) {
  process.stderr.write(`screenshots: ${redact(message)}\n`)
  process.exit(1)
}

const log = (message) => process.stdout.write(`${redact(message)}\n`)

// ---------- checks before anything runs ----------

const nodeMajor = Number(process.versions.node.split('.')[0])
if (nodeMajor < REQUIRED_NODE_MAJOR) {
  fail(
    `Node ${REQUIRED_NODE_MAJOR} or newer is required (this is ${process.versions.node}); ` +
      `see .nvmrc in the repository root.`,
  )
}

let args
try {
  args = parseArgs({
    options: {
      spec: { type: 'string' },
      route: { type: 'string' },
      param: { type: 'string', multiple: true, default: [] },
      name: { type: 'string' },
      end: { type: 'boolean', default: false },
      help: { type: 'boolean', default: false },
    },
  }).values
} catch (error) {
  fail(error.message)
}

if (args.help || !args.spec || !args.route) {
  log(
    'Usage: npm run screenshots -- --spec <spec> --route <route name> [--param key=value]... [--name <file name>] [--end]\n' +
      '  --spec   folder in docs/screenshots (e.g. 006b)\n' +
      '  --route  route name from web/shared/routes/map.ts (e.g. site.settings)\n' +
      '  --param  route parameter (e.g. workspace=rondelek), repeatable\n' +
      '  --name   file name without width (default: the route name with "-" for ".")\n' +
      '  --end    also a screenshot scrolled to the end (<name>-<width>-end.jpg)\n' +
      'Environment: MOST_DEV_API_URL (local API, default http://localhost:5080),\n' +
      '             MOST_SCREENSHOT_EMAIL, MOST_SCREENSHOT_PASSWORD (local account).',
  )
  process.exit(args.help ? 0 : 1)
}

if (!/^[0-9]{3}[a-z]?$/.test(args.spec))
  fail(`--spec must look like 006 or 006b, not "${args.spec}".`)
const fileName = args.name ?? args.route.replaceAll('.', '-')
if (!/^[a-z0-9-]+$/.test(fileName))
  fail(`--name may contain only a-z, 0-9 and "-", not "${fileName}".`)

const apiUrl = new URL(process.env.MOST_DEV_API_URL || 'http://localhost:5080')
if (!LOCAL_HOSTS.has(apiUrl.hostname)) {
  fail(
    `MOST_DEV_API_URL must point at a local API (localhost, 127.0.0.1 or [::1]), not ${apiUrl.host}. ` +
      'Screenshots never sign in to a shared or production API.',
  )
}

if (secrets.length < 2) {
  fail(
    'Set MOST_SCREENSHOT_EMAIL and MOST_SCREENSHOT_PASSWORD (a local account that can open the page).',
  )
}

if (!existsSync(join(publicDir, 'index.html'))) {
  fail('No built panel in .output/public: run "npm run generate" first.')
}

const { mostRoutes, resolveMostPath } = await import('../../shared/routes/map.ts')
if (!(args.route in mostRoutes)) fail(`Unknown route "${args.route}" (web/shared/routes/map.ts).`)
const params = Object.fromEntries(
  args.param.map((pair) => {
    const index = pair.indexOf('=')
    if (index <= 0) fail(`--param must be key=value, not "${pair}".`)
    return [pair.slice(0, index), pair.slice(index + 1)]
  }),
)
let targetPath
try {
  targetPath = resolveMostPath(args.route, params)
} catch (error) {
  fail(error.message)
}

// ---------- server: .output/public + /api → local API ----------

const CONTENT_TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.webp': 'image/webp',
  '.ico': 'image/x-icon',
  '.woff2': 'font/woff2',
  '.woff': 'font/woff',
  '.txt': 'text/plain; charset=utf-8',
}

function serveStatic(req, res) {
  const pathname = decodeURIComponent(new URL(req.url ?? '/', 'http://localhost').pathname)
  const file = normalize(join(publicDir, pathname))
  if (!file.startsWith(publicDir + sep) && file !== publicDir) {
    res.writeHead(400).end()
    return
  }
  let target = file
  if (!existsSync(target) || statSync(target).isDirectory()) {
    // Like staticwebapp.config.json: a path without an extension is a page of the SPA.
    if (extname(pathname) !== '') {
      res.writeHead(404).end()
      return
    }
    target = join(publicDir, 'index.html')
  }
  res.writeHead(200, {
    'content-type': CONTENT_TYPES[extname(target)] ?? 'application/octet-stream',
  })
  createReadStream(target).pipe(res)
}

function proxyApi(req, res) {
  const send = apiUrl.protocol === 'https:' ? httpsRequest : httpRequest
  const upstream = send(
    {
      protocol: apiUrl.protocol,
      hostname: apiUrl.hostname.replace(/^\[|\]$/g, ''),
      port: apiUrl.port,
      method: req.method,
      path: req.url,
      headers: req.headers,
      rejectUnauthorized: false,
    },
    (answer) => {
      res.writeHead(answer.statusCode ?? 502, answer.headers)
      answer.pipe(res)
    },
  )
  upstream.on('error', () => {
    if (!res.headersSent) res.writeHead(502, { 'content-type': 'text/plain' })
    res.end('API unreachable')
  })
  req.pipe(upstream)
}

const server = createServer((req, res) => {
  if ((req.url ?? '').startsWith('/api/') || req.url === '/api') proxyApi(req, res)
  else serveStatic(req, res)
})
await new Promise((done) => server.listen(0, '127.0.0.1', done))
const origin = `http://localhost:${server.address().port}`

// ---------- browser ----------

const { chromium } = await import('playwright-core')

async function launchBrowser() {
  for (const channel of ['msedge', 'chrome']) {
    try {
      return await chromium.launch({ channel, headless: true })
    } catch {
      // try the next one
    }
  }
  return null
}

const browser = await launchBrowser()
if (!browser) {
  server.close()
  fail(
    'Neither Microsoft Edge nor Google Chrome was found. Install one of them (Playwright browsers are not used).',
  )
}

/** Horizontal overflow of the page and of its vertical scroll areas (UDashboardPanel) at the current width. */
function measureOverflow() {
  const problems = []
  const root = document.documentElement
  if (root.scrollWidth > root.clientWidth)
    problems.push(`document: ${root.scrollWidth} > ${root.clientWidth}`)
  for (const element of document.querySelectorAll('*')) {
    const style = getComputedStyle(element)
    const scrollsVertically = ['auto', 'scroll'].includes(style.overflowY)
    const meantToScrollSideways = ['auto', 'scroll'].includes(style.overflowX) && !scrollsVertically
    if (!scrollsVertically || meantToScrollSideways) continue
    if (element.clientHeight < window.innerHeight / 2) continue
    if (element.scrollWidth > element.clientWidth) {
      const label = element.tagName.toLowerCase() + (element.id ? `#${element.id}` : '')
      problems.push(`${label}: ${element.scrollWidth} > ${element.clientWidth}`)
    }
  }
  return problems
}

function scrollToEnd() {
  window.scrollTo(0, document.documentElement.scrollHeight)
  for (const element of document.querySelectorAll('*')) {
    if (['auto', 'scroll'].includes(getComputedStyle(element).overflowY))
      element.scrollTop = element.scrollHeight
  }
}

async function settle(page) {
  await page.waitForLoadState('networkidle')
  await page.evaluate(() => document.fonts.ready)
  await page.waitForTimeout(300)
}

let exitCode = 0
try {
  const context = await browser.newContext({
    viewport: { width: 1440, height: HEIGHTS[1440] },
    locale: 'pl-PL',
  })
  const page = await context.newPage()

  // Sign in once; the session (cookies) serves every width.
  try {
    await page.goto(origin + resolveMostPath('auth.signIn'))
    await page.locator('input[type="email"]').fill(process.env.MOST_SCREENSHOT_EMAIL ?? '')
    await page.locator('input[type="password"]').fill(process.env.MOST_SCREENSHOT_PASSWORD ?? '')
    await page.locator('button[type="submit"]').click()
    const signInPath = resolveMostPath('auth.signIn')
    await page.waitForURL((url) => url.pathname !== signInPath, { timeout: 15_000 })
  } catch {
    throw new Error(
      'Signing in failed: check that the local API runs at MOST_DEV_API_URL and that the account in ' +
        'MOST_SCREENSHOT_EMAIL / MOST_SCREENSHOT_PASSWORD exists.',
    )
  }

  const outputDir = join(repoDir, 'docs', 'screenshots', args.spec)
  mkdirSync(outputDir, { recursive: true })

  for (const width of WIDTHS) {
    await page.setViewportSize({ width, height: HEIGHTS[width] })
    await page.goto(origin + targetPath)
    await settle(page)
    if (new URL(page.url()).pathname !== targetPath) {
      throw new Error(
        `The page redirected to ${new URL(page.url()).pathname} (no access or unknown address?).`,
      )
    }
    const file = join(outputDir, `${fileName}-${width}.jpg`)
    await page.screenshot({ path: file, type: 'jpeg', quality: 85 })
    log(`saved ${file.slice(repoDir.length + 1).replaceAll(sep, '/')}`)

    if (args.end) {
      await page.evaluate(scrollToEnd)
      await page.waitForTimeout(300)
      const endFile = join(outputDir, `${fileName}-${width}-end.jpg`)
      await page.screenshot({ path: endFile, type: 'jpeg', quality: 85 })
      log(`saved ${endFile.slice(repoDir.length + 1).replaceAll(sep, '/')}`)
    }
  }

  await page.setViewportSize({ width: OVERFLOW_WIDTH, height: HEIGHTS[OVERFLOW_WIDTH] })
  await page.goto(origin + targetPath)
  await settle(page)
  const problems = await page.evaluate(measureOverflow)
  if (problems.length === 0) {
    log(`${OVERFLOW_WIDTH} px: no horizontal scrolling (document and scroll areas).`)
  } else {
    log(`${OVERFLOW_WIDTH} px: HORIZONTAL SCROLLING\n  ${problems.join('\n  ')}`)
    exitCode = 1
  }
} catch (error) {
  process.stderr.write(
    `screenshots: ${redact(error instanceof Error ? error.message.split('\n')[0] : error)}\n`,
  )
  exitCode = 1
} finally {
  await browser.close()
  server.close()
}
process.exit(exitCode)
