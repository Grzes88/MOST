#!/usr/bin/env node
// PostToolUse hook (Edit|Write): formats the edited file with Prettier when it is in web/** (the apps' own
// .prettierrc.json and .prettierignore apply). One file only, so it stays fast; files Prettier does not know
// (--ignore-unknown) and files outside web/ are left alone. Never blocks: a formatting problem shows up in
// `npm run lint` anyway.

import { execFileSync } from 'node:child_process'
import { existsSync } from 'node:fs'
import { isAbsolute, join, relative, resolve, sep } from 'node:path'
import { pathToFileURL } from 'node:url'

const FORMATTED_EXTENSIONS = new Set([
  '.vue', '.ts', '.mts', '.cts', '.js', '.mjs', '.cjs', '.json', '.css', '.md', '.yml', '.yaml', '.html',
])
const SKIPPED_DIRECTORIES = new Set(['node_modules', '.nuxt', '.output', 'dist', 'coverage'])

/**
 * The app directory (web/<app>) to run Prettier in for a file, or null when the file is not formatted.
 * @param {string} projectDir
 * @param {string} filePath absolute or relative to cwd
 * @param {string} cwd
 */
export function formatTarget(projectDir, filePath, cwd) {
  if (typeof filePath !== 'string' || filePath.length === 0) return null
  const absolute = isAbsolute(filePath) ? filePath : resolve(cwd, filePath)
  const fromProject = relative(projectDir, absolute)
  if (fromProject.startsWith('..') || isAbsolute(fromProject)) return null

  const parts = fromProject.split(sep).flatMap((part) => part.split('/'))
  if (parts[0] !== 'web' || parts.length < 3) return null
  if (parts.some((part) => SKIPPED_DIRECTORIES.has(part))) return null

  const dot = absolute.lastIndexOf('.')
  const extension = dot >= 0 ? absolute.slice(dot).toLowerCase() : ''
  if (!FORMATTED_EXTENSIONS.has(extension)) return null

  return { appDir: join(projectDir, 'web', parts[1]), file: absolute }
}

async function main() {
  let input = ''
  for await (const chunk of process.stdin) input += chunk
  let payload
  try {
    payload = JSON.parse(input)
  } catch {
    return
  }

  const projectDir = process.env.CLAUDE_PROJECT_DIR || payload.cwd || process.cwd()
  const target = formatTarget(projectDir, payload?.tool_input?.file_path, payload.cwd || projectDir)
  if (!target || !existsSync(target.file)) return

  // The only installed Prettier is the panel's (web/admin); its version is the one CI checks with.
  const prettier = join(projectDir, 'web', 'admin', 'node_modules', 'prettier', 'bin', 'prettier.cjs')
  if (!existsSync(prettier)) return

  try {
    execFileSync(process.execPath, [prettier, '--write', '--ignore-unknown', '--log-level', 'warn', target.file], {
      cwd: target.appDir,
      stdio: ['ignore', 'ignore', 'pipe'],
      timeout: 20_000,
    })
  } catch (error) {
    const details = error?.stderr?.toString().trim()
    process.stderr.write(`Prettier could not format ${target.file}${details ? `:\n${details}` : '.'}\n`)
  }
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  await main()
}
