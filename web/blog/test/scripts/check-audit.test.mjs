// Tests of scripts/check-audit.mjs (npm audit exceptions): node --test test/scripts (CI, job "Admin panel (Vue)").
// Outside Vitest on purpose: the script runs in plain Node before the app is built.

import assert from 'node:assert/strict'
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { after, describe, it } from 'node:test'
import { blockingAdvisories, evaluate, loadExceptions } from '../../scripts/check-audit.mjs'

const HIGH = 'GHSA-xm6h-2993-3ch9'
const MODERATE = 'GHSA-5crp-9r3c-p9vr'

const report = {
  vulnerabilities: {
    tar: {
      severity: 'high',
      via: [
        {
          url: `https://github.com/advisories/${HIGH}`,
          severity: 'high',
          name: 'tar',
          title: 'High one',
        },
        {
          url: `https://github.com/advisories/${MODERATE}`,
          severity: 'moderate',
          name: 'tar',
          title: 'Moderate',
        },
      ],
    },
    // Vulnerable only through tar: the advisory is reported once, under tar.
    '@mapbox/node-pre-gyp': { severity: 'high', via: ['tar'] },
  },
}

const directory = mkdtempSync(join(tmpdir(), 'check-audit-'))
after(() => rmSync(directory, { recursive: true, force: true }))

const writeExceptions = (name, content) => {
  const path = join(directory, name)
  writeFileSync(path, JSON.stringify(content))
  return path
}

describe('blockingAdvisories', () => {
  it('returns only high and critical advisories, each once', () => {
    assert.deepEqual(
      blockingAdvisories(report).map((advisory) => advisory.id),
      [HIGH],
    )
  })
})

describe('evaluate', () => {
  const exception = { id: HIGH, reason: 'Build-time only.', expires: '2027-01-31' }

  it('excepts an advisory while the exception is valid (up to and including the expiry date)', () => {
    for (const today of ['2026-12-09', '2027-01-31']) {
      const result = evaluate(report, [exception], today)
      assert.deepEqual(result.failing, [], today)
      assert.deepEqual(
        result.excepted.map((advisory) => advisory.id),
        [HIGH],
      )
    }
  })

  it('fails an advisory once its exception has expired', () => {
    const result = evaluate(report, [exception], '2027-02-01')
    assert.deepEqual(
      result.failing.map((advisory) => advisory.id),
      [HIGH],
    )
    assert.deepEqual(
      result.expired.map((advisory) => advisory.id),
      [HIGH],
    )
    assert.deepEqual(result.excepted, [])
  })

  it('fails an advisory without an exception', () => {
    const result = evaluate(report, [], '2026-12-09')
    assert.deepEqual(
      result.failing.map((advisory) => advisory.id),
      [HIGH],
    )
  })
})

describe('loadExceptions', () => {
  it('returns no exceptions when the file does not exist', () => {
    assert.deepEqual(loadExceptions(join(directory, 'missing.json')), [])
  })

  it('reads valid exceptions', () => {
    const path = writeExceptions('valid.json', {
      exceptions: [{ id: HIGH, reason: 'Build-time only.', expires: '2027-01-31' }],
    })
    assert.deepEqual(loadExceptions(path), [
      { id: HIGH, reason: 'Build-time only.', expires: '2027-01-31' },
    ])
  })

  it('rejects an exception without an id, a reason or an expiry date', () => {
    const invalid = [
      { id: 'CVE-2026-0001', reason: 'x', expires: '2027-01-31' },
      { id: HIGH, reason: ' ', expires: '2027-01-31' },
      { id: HIGH, reason: 'x' },
      { id: HIGH, reason: 'x', expires: '31.01.2027' },
    ]
    invalid.forEach((entry, index) => {
      const path = writeExceptions(`invalid-${index}.json`, { exceptions: [entry] })
      assert.throws(() => loadExceptions(path), undefined, JSON.stringify(entry))
    })
  })
})
