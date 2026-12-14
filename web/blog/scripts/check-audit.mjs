// npm audit of the blog, the same check as web/admin/scripts/check-audit.mjs (docs/security.md): every dependency (dev ones too), fails on high and critical.
// Exceptions only from audit-exceptions.json: { "exceptions": [{ "id": "GHSA-…", "reason": "…", "expires": "YYYY-MM-DD" }] }.
// An exception works up to and including its expiry date; after it the advisory fails the check again.
// Prints only the scan result (advisory ids, packages, titles), never the raw report.
import { spawnSync } from 'node:child_process'
import { existsSync, readFileSync } from 'node:fs'
import { fileURLToPath, pathToFileURL } from 'node:url'

export const BLOCKING_SEVERITIES = new Set(['high', 'critical'])
const GHSA_ID = /^GHSA(-[23456789cfghjmpqrvwx]{4}){3}$/
const DATE = /^\d{4}-\d{2}-\d{2}$/

/** Reads the exceptions file; a missing file means no exceptions. Throws on an invalid file. */
export function loadExceptions(path) {
  if (!existsSync(path)) return []
  const data = JSON.parse(readFileSync(path, 'utf8'))
  if (!Array.isArray(data?.exceptions)) throw new Error(`${path}: "exceptions" must be an array.`)
  return data.exceptions.map((entry, index) => {
    const where = `${path}: exceptions[${index}]`
    if (typeof entry?.id !== 'string' || !GHSA_ID.test(entry.id)) {
      throw new Error(`${where}: "id" must be a GHSA identifier.`)
    }
    if (typeof entry.reason !== 'string' || entry.reason.trim().length === 0) {
      throw new Error(`${where}: "reason" is required.`)
    }
    if (
      typeof entry.expires !== 'string' ||
      !DATE.test(entry.expires) ||
      isNaN(Date.parse(entry.expires))
    ) {
      throw new Error(`${where}: "expires" must be a date (YYYY-MM-DD).`)
    }
    return { id: entry.id, reason: entry.reason, expires: entry.expires }
  })
}

/** Advisories of severity high or critical from an `npm audit --json` report (format of npm 7+). */
export function blockingAdvisories(report) {
  const advisories = new Map()
  for (const [name, vulnerability] of Object.entries(report?.vulnerabilities ?? {})) {
    for (const via of vulnerability.via ?? []) {
      // A string means "vulnerable through another package", which is listed separately.
      if (typeof via !== 'object' || !BLOCKING_SEVERITIES.has(via.severity)) continue
      const id = String(via.url ?? '')
        .split('/')
        .pop()
      if (!advisories.has(id)) {
        advisories.set(id, {
          id,
          severity: via.severity,
          packageName: via.name ?? name,
          title: via.title ?? '',
        })
      }
    }
  }
  return [...advisories.values()].sort((a, b) => a.id.localeCompare(b.id))
}

/**
 * Splits the blocking advisories into failing and excepted ones. `today` is a UTC date string (YYYY-MM-DD).
 * An exception is valid while today <= expires.
 */
export function evaluate(report, exceptions, today) {
  const byId = new Map(exceptions.map((exception) => [exception.id, exception]))
  const failing = []
  const excepted = []
  const expired = []
  for (const advisory of blockingAdvisories(report)) {
    const exception = byId.get(advisory.id)
    if (exception && today <= exception.expires) {
      excepted.push({ ...advisory, exception })
    } else {
      if (exception) expired.push({ ...advisory, exception })
      failing.push(advisory)
    }
  }
  return { failing, excepted, expired }
}

function runNpmAudit(cwd) {
  // npm_execpath points at npm's CLI when the script runs through "npm run"; no shell, works on Windows too.
  const npmCli = process.env.npm_execpath
  const [command, args] = npmCli
    ? [process.execPath, [npmCli, 'audit', '--json']]
    : ['npm', ['audit', '--json']]
  const result = spawnSync(command, args, { cwd, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })
  try {
    return JSON.parse(result.stdout)
  } catch {
    throw new Error(`npm audit did not return a JSON report (exit code ${result.status}).`)
  }
}

function main() {
  const root = fileURLToPath(new URL('..', import.meta.url))
  const exceptions = loadExceptions(
    fileURLToPath(new URL('../audit-exceptions.json', import.meta.url)),
  )
  const report = runNpmAudit(root)
  if (report.error)
    throw new Error(
      `npm audit failed: ${report.error.summary ?? report.error.code ?? 'unknown error'}`,
    )

  const today = new Date().toISOString().slice(0, 10)
  const { failing, excepted, expired } = evaluate(report, exceptions, today)
  const line = (advisory) =>
    `${advisory.id} ${advisory.severity} ${advisory.packageName}: ${advisory.title}`

  for (const advisory of excepted) {
    console.log(`Excepted until ${advisory.exception.expires}: ${line(advisory)}`)
  }
  for (const advisory of expired) {
    console.error(`Exception expired on ${advisory.exception.expires}: ${advisory.id}`)
  }
  for (const advisory of failing) console.error(line(advisory))

  const counts = report.metadata?.vulnerabilities ?? {}
  console.log(
    `npm audit: ${counts.critical ?? 0} critical, ${counts.high ?? 0} high, ${counts.moderate ?? 0} moderate, ` +
      `${counts.low ?? 0} low; ${failing.length} high/critical advisories failing, ${excepted.length} excepted.`,
  )
  if (failing.length > 0) process.exitCode = 1
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  try {
    main()
  } catch (error) {
    console.error(error.message)
    process.exitCode = 1
  }
}
