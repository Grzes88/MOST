// npm run agents:sync — copies the skills from .agents/skills (the source, Agent Skills standard) to .claude/skills,
// which Claude Code reads. Copies, not symlinks: those need extra rights on Windows.
// npm run agents:check (--check) only compares and fails when they differ (CI, job "Agent rules").

import { existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs'
import { dirname, join, relative, resolve } from 'node:path'
import { fileURLToPath, pathToFileURL } from 'node:url'

export const SOURCE = '.agents/skills'
export const COPY = '.claude/skills'

function filesIn(directory) {
  if (!existsSync(directory)) return []
  return readdirSync(directory, { recursive: true, withFileTypes: true })
    .filter((entry) => !entry.isDirectory())
    .map((entry) => relative(directory, join(entry.parentPath, entry.name)).replaceAll('\\', '/'))
    .sort()
}

/** Differences between the source and the copy: `{ file, kind: 'missing' | 'different' | 'extra' }`. */
export function compare(root) {
  const source = join(root, SOURCE)
  const copy = join(root, COPY)
  const sourceFiles = filesIn(source)
  const copyFiles = filesIn(copy)
  const same = (file) => readFileSync(join(source, file)).equals(readFileSync(join(copy, file)))
  return [
    ...sourceFiles.filter((file) => !copyFiles.includes(file)).map((file) => ({ file, kind: 'missing' })),
    ...sourceFiles
      .filter((file) => copyFiles.includes(file) && !same(file))
      .map((file) => ({ file, kind: 'different' })),
    ...copyFiles.filter((file) => !sourceFiles.includes(file)).map((file) => ({ file, kind: 'extra' })),
  ]
}

/** Makes the copy identical to the source, also removing files that are not in the source. */
export function sync(root) {
  if (filesIn(join(root, SOURCE)).length === 0) throw new Error(`${SOURCE} has no files: refusing to empty ${COPY}.`)
  const changes = compare(root)
  for (const { file, kind } of changes) {
    const target = join(root, COPY, file)
    if (kind === 'extra') {
      rmSync(target)
    } else {
      mkdirSync(dirname(target), { recursive: true })
      writeFileSync(target, readFileSync(join(root, SOURCE, file)))
    }
  }
  return changes
}

function main() {
  const root = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..')
  if (process.argv.includes('--check')) {
    const differences = compare(root)
    for (const { file, kind } of differences) console.error(`${kind}: ${COPY}/${file}`)
    if (differences.length > 0) {
      console.error(`\n${COPY} differs from ${SOURCE}. Edit skills in ${SOURCE} and run: npm run agents:sync`)
      process.exitCode = 1
    } else {
      console.log(`${COPY} is identical to ${SOURCE}.`)
    }
    return
  }
  const changes = sync(root)
  for (const { file, kind } of changes) console.log(`${kind === 'extra' ? 'removed' : 'copied'}: ${COPY}/${file}`)
  console.log(changes.length === 0 ? 'Skills are already in sync.' : `Synced ${changes.length} file(s).`)
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) main()
