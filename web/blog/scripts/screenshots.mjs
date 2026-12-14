// Screenshots of the blog for the UI Definition of Done (AGENTS.md): every key screen at 390 px and 1440 px into
// docs/screenshots/<spec>/, and a check that nothing scrolls sideways at 360 px.
//
//   npm run generate:fixture
//   npm run preview -- --port 4173          (in another terminal)
//   npm run screenshots -- --spec 006c [--origin http://localhost:4173]
//
// The fixture's photos live on the fictional https://media.blog.example: requests to it are answered here with
// neutral placeholder images, so the screenshots show the layout with photos. The browser is the system's Edge
// (or Chrome) through playwright-core; no Playwright browsers are downloaded.
import { mkdirSync } from 'node:fs'
import { dirname, join, resolve, sep } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parseArgs } from 'node:util'

const WIDTHS = [390, 1440]
const OVERFLOW_WIDTH = 360
const HEIGHTS = { 360: 780, 390: 844, 1440: 900 }
const MEDIA = 'https://media.blog.example/**'
const RECIPE = '/przepisy/zurek-na-domowym-zakwasie'

const repoDir = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', '..')
const args = parseArgs({
  options: {
    spec: { type: 'string', default: '006c' },
    origin: { type: 'string', default: 'http://localhost:4173' },
  },
}).values

const log = (message) => process.stdout.write(`${message}\n`)

/** The screens: a name, the address, what to do before the shot, and the widths it is taken at. */
const SCREENS = [
  { name: 'home', path: '/' },
  { name: 'home-end', path: '/', prepare: (page) => page.evaluate(() => window.scrollTo(0, 1e6)) },
  { name: 'recipe', path: RECIPE },
  {
    name: 'recipe-ingredients',
    path: RECIPE,
    prepare: (page) =>
      page.locator('#ingredients-title').evaluate((element) => element.scrollIntoView()),
    widths: [390],
  },
  {
    name: 'recipe-end',
    path: RECIPE,
    prepare: (page) => page.evaluate(() => window.scrollTo(0, 1e6)),
  },
  { name: 'recipes', path: '/przepisy' },
  { name: 'search', path: '/szukaj?q=zupa' },
  {
    name: 'menu',
    path: '/',
    prepare: (page) => page.getByRole('button', { name: 'Otwórz menu' }).click(),
    widths: [390],
  },
  {
    name: 'cook-step',
    path: `${RECIPE}#gotowanie`,
    prepare: async (page) => {
      await page.getByRole('dialog').getByRole('button', { name: 'Przejdź do kroku 3' }).click()
      await page
        .getByRole('dialog')
        .getByRole('button', { name: /Uruchom minutnik/ })
        .click()
      await page.getByRole('dialog').getByRole('button', { name: 'Więcej porcji' }).click()
      await page.waitForTimeout(2_200)
    },
  },
  {
    name: 'cook-finish',
    path: `${RECIPE}#gotowanie`,
    prepare: async (page) => {
      await page.getByRole('dialog').getByRole('button', { name: 'Przejdź do kroku 6' }).click()
      await page.getByRole('dialog').getByRole('button', { name: /Dalej/ }).click()
    },
  },
]

/** A warm placeholder in place of a photo (SVG, sized by the image box). */
function placeholder(url) {
  const hue = [...url].reduce((sum, char) => sum + char.charCodeAt(0), 0) % 40
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 800 600"><defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="hsl(${20 + hue} 45% 62%)"/><stop offset="1" stop-color="hsl(${10 + hue} 40% 38%)"/></linearGradient></defs><rect width="800" height="600" fill="url(#g)"/><circle cx="400" cy="320" r="190" fill="hsl(${30 + hue} 35% 88%)" opacity=".55"/><circle cx="400" cy="320" r="140" fill="hsl(${15 + hue} 55% 50%)" opacity=".7"/></svg>`
}

async function settle(page) {
  await page.waitForLoadState('networkidle')
  await page.evaluate(() => document.fonts.ready)
  await page.waitForTimeout(300)
}

function measureOverflow() {
  const root = document.documentElement
  const problems =
    root.scrollWidth > root.clientWidth
      ? [`document: ${root.scrollWidth} > ${root.clientWidth}`]
      : []
  for (const element of document.querySelectorAll('[role="dialog"]')) {
    if (element.scrollWidth > element.clientWidth)
      problems.push(`dialog: ${element.scrollWidth} > ${element.clientWidth}`)
  }
  return problems
}

const { chromium } = await import('playwright-core')
let browser = null
for (const channel of ['msedge', 'chrome']) {
  browser = await chromium.launch({ channel, headless: true }).catch(() => null)
  if (browser) break
}
if (!browser) {
  process.stderr.write('screenshots: neither Microsoft Edge nor Google Chrome was found.\n')
  process.exit(1)
}

let exitCode = 0
try {
  const outputDir = join(repoDir, 'docs', 'screenshots', args.spec)
  mkdirSync(outputDir, { recursive: true })

  for (const width of [...WIDTHS, OVERFLOW_WIDTH]) {
    // A new context per width: fresh localStorage, so the cooking mode starts from step 1 each time.
    for (const screen of SCREENS) {
      if (width !== OVERFLOW_WIDTH && screen.widths && !screen.widths.includes(width)) continue
      const context = await browser.newContext({
        viewport: { width, height: HEIGHTS[width] },
        locale: 'pl-PL',
        timezoneId: 'Europe/Warsaw',
      })
      await context.route(MEDIA, (route) =>
        route.fulfill({ contentType: 'image/svg+xml', body: placeholder(route.request().url()) }),
      )
      const page = await context.newPage()
      const errors = []
      page.on('console', (message) => message.type() === 'error' && errors.push(message.text()))
      page.on('pageerror', (error) => errors.push(error.message))
      await page.goto(args.origin + screen.path)
      await settle(page)
      if (screen.prepare) {
        await screen.prepare(page)
        await settle(page)
      }
      if (errors.length) {
        log(`${screen.name} ${width}: CONSOLE ERRORS\n  ${errors.join('\n  ')}`)
        exitCode = 1
      }
      if (width === OVERFLOW_WIDTH) {
        const problems = await page.evaluate(measureOverflow)
        log(
          `${OVERFLOW_WIDTH} px ${screen.name}: ${problems.length ? `HORIZONTAL SCROLLING ${problems.join(', ')}` : 'ok'}`,
        )
        if (problems.length) exitCode = 1
      } else {
        const file = join(outputDir, `blog-${screen.name}-${width}.jpg`)
        await page.screenshot({ path: file, type: 'jpeg', quality: 85 })
        log(`saved ${file.slice(repoDir.length + 1).replaceAll(sep, '/')}`)
      }
      await context.close()
    }
  }
} catch (error) {
  process.stderr.write(
    `screenshots: ${error instanceof Error ? error.message.split('\n')[0] : error}\n`,
  )
  exitCode = 1
} finally {
  await browser.close()
}
process.exit(exitCode)
