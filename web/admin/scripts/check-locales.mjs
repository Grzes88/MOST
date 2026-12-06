// Checks the locale files of the app (i18n/locales) and of every layer (layers/<module>/i18n/locales):
// - in each directory every language has exactly the same keys;
// - every directory has the same languages;
// - no key is defined in two directories (the files are merged into one set of messages).
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { join, relative } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = fileURLToPath(new URL('..', import.meta.url))

function flatten(value, prefix = '') {
  if (value === null || typeof value !== 'object' || Array.isArray(value)) {
    return [prefix]
  }
  return Object.entries(value).flatMap(([key, child]) =>
    flatten(child, prefix ? `${prefix}.${key}` : key),
  )
}

const layersDir = join(root, 'layers')
const directories = [
  join(root, 'i18n', 'locales'),
  ...(existsSync(layersDir)
    ? readdirSync(layersDir, { withFileTypes: true })
        .filter((entry) => entry.isDirectory())
        .map((entry) => join(layersDir, entry.name, 'i18n', 'locales'))
        .filter((dir) => existsSync(dir))
    : []),
]

let failed = false
const fail = (message) => {
  failed = true
  console.error(message)
}

const owners = new Map()
let expectedLanguages = null
let total = 0

for (const dir of directories) {
  const name = relative(root, dir).replaceAll('\\', '/')
  const locales = readdirSync(dir)
    .filter((file) => file.endsWith('.json'))
    .map((file) => ({
      name: file.replace(/\.json$/, ''),
      keys: new Set(flatten(JSON.parse(readFileSync(join(dir, file), 'utf8')))),
    }))

  const languages = locales
    .map((l) => l.name)
    .sort()
    .join(', ')
  expectedLanguages ??= languages
  if (locales.length < 2) {
    fail(`${name}: expected at least two locale files.`)
  }
  if (languages !== expectedLanguages) {
    fail(`${name}: languages ${languages}, expected ${expectedLanguages}.`)
  }

  const allKeys = new Set(locales.flatMap((locale) => [...locale.keys]))
  for (const locale of locales) {
    const missing = [...allKeys].filter((key) => !locale.keys.has(key)).sort()
    if (missing.length > 0) {
      fail(`${name}/${locale.name}.json is missing ${missing.length} key(s):`)
      for (const key of missing) {
        console.error(`  - ${key}`)
      }
    }
  }

  for (const key of allKeys) {
    const other = owners.get(key)
    if (other) {
      fail(`${name}: key "${key}" is also defined in ${other}.`)
    } else {
      owners.set(key, name)
    }
  }
  total += allKeys.size
}

if (failed) {
  process.exit(1)
}

console.log(
  `Locale keys match in ${directories.length} directories (${expectedLanguages}; ${total} keys per language).`,
)
