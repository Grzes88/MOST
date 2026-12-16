// npm run agents:setup — turns on the git hooks of this repository (.githooks) in the current clone.
// Run once per clone; worktrees share the setting.

import { execFileSync, spawnSync } from 'node:child_process'
import { authorProblem } from '../../.githooks/lib/git-rules.mjs'

const HOOKS_PATH = '.githooks'

const previous = spawnSync('git', ['config', '--local', '--get', 'core.hooksPath'], { encoding: 'utf8' }).stdout.trim()
execFileSync('git', ['config', '--local', 'core.hooksPath', HOOKS_PATH])
console.log(`Git hooks are on: core.hooksPath = ${HOOKS_PATH}${previous && previous !== HOOKS_PATH ? ` (was: ${previous})` : ''}.`)

const ident = spawnSync('git', ['var', 'GIT_AUTHOR_IDENT'], { encoding: 'utf8' })
const problem = ident.status === 0 ? authorProblem(ident.stdout) : 'The commit author is not set.'
if (problem) console.warn(`\nWarning: commits will be refused. ${problem}`)
