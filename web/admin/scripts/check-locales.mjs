// Fails when the locale files in src/locales do not have exactly the same set of keys.
import { readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { fileURLToPath } from 'node:url'

const localesDir = fileURLToPath(new URL('../src/locales', import.meta.url))

function flatten(value, prefix = '') {
  if (value === null || typeof value !== 'object' || Array.isArray(value)) {
    return [prefix]
  }
  return Object.entries(value).flatMap(([key, child]) =>
    flatten(child, prefix ? `${prefix}.${key}` : key),
  )
}

const locales = readdirSync(localesDir)
  .filter((file) => file.endsWith('.json'))
  .map((file) => ({
    name: file.replace(/\.json$/, ''),
    keys: new Set(flatten(JSON.parse(readFileSync(join(localesDir, file), 'utf8')))),
  }))

if (locales.length < 2) {
  console.error(`Expected at least two locale files in ${localesDir}.`)
  process.exit(1)
}

const allKeys = new Set(locales.flatMap((locale) => [...locale.keys]))
let failed = false

for (const locale of locales) {
  const missing = [...allKeys].filter((key) => !locale.keys.has(key)).sort()
  if (missing.length > 0) {
    failed = true
    console.error(`${locale.name}.json is missing ${missing.length} key(s):`)
    for (const key of missing) {
      console.error(`  - ${key}`)
    }
  }
}

if (failed) {
  process.exit(1)
}

console.log(
  `Locale keys match: ${locales.map((l) => l.name).join(', ')} (${allKeys.size} keys each).`,
)
