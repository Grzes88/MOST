// Gzip weight of the JavaScript a generated page loads at start (its module script and modulepreloads), for the PR
// (spec 006c, "JS tylko tam, gdzie potrzebny"). After `npm run generate:fixture`:
//   node scripts/js-weight.mjs /przepisy/zurek-na-domowym-zakwasie [/ …]
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'
import { gzipSync } from 'node:zlib'

const publicDir = fileURLToPath(new URL('../.output/public', import.meta.url))
const paths = process.argv.slice(2)
if (paths.length === 0) paths.push('/')

for (const path of paths) {
  const html = readFileSync(join(publicDir, path, 'index.html'), 'utf8')
  const scripts = new Set(
    [
      ...html.matchAll(
        /<(?:script[^>]*\ssrc|link[^>]*rel="modulepreload"[^>]*\shref)="(\/_nuxt\/[^"]+\.js)"/g,
      ),
    ].map((match) => match[1]),
  )
  let total = 0
  for (const script of scripts) {
    total += gzipSync(readFileSync(join(publicDir, script)), { level: 9 }).length
  }
  const css = [...html.matchAll(/<link rel="stylesheet" href="(\/_nuxt\/[^"]+\.css)"/g)].reduce(
    (sum, match) => sum + gzipSync(readFileSync(join(publicDir, match[1])), { level: 9 }).length,
    0,
  )
  process.stdout.write(
    `${path}: JS ${(total / 1024).toFixed(1)} KB gzip (${scripts.size} files), CSS ${(css / 1024).toFixed(1)} KB gzip, ` +
      `HTML ${(gzipSync(html).length / 1024).toFixed(1)} KB gzip\n`,
  )
}
