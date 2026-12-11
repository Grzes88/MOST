// Runs a git hook: node run.mjs <hook> [arguments from git]. Called by the files in .githooks.
// Exit code 1 with the reason on stderr stops the commit or the push.

import { execFileSync, spawnSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { authorProblem, messageProblem, pushProblem, withoutComments } from './git-rules.mjs'

const succeeds = (...args) => spawnSync('git', args, { stdio: 'ignore' }).status === 0

const hooks = {
  'pre-commit': () =>
    // Includes --author, -c user.name and GIT_AUTHOR_*: git passes them to the hook.
    authorProblem(execFileSync('git', ['var', 'GIT_AUTHOR_IDENT'], { encoding: 'utf8' })),
  'commit-msg': ([file]) => messageProblem(withoutComments(readFileSync(file, 'utf8'))),
  'pre-push': () =>
    pushProblem(readFileSync(0, 'utf8'), {
      hasCommit: (sha) => succeeds('cat-file', '-e', `${sha}^{commit}`),
      isAncestor: (older, newer) => succeeds('merge-base', '--is-ancestor', older, newer),
    }),
}

const [name, ...args] = process.argv.slice(2)
// An unknown hook or an exception also ends with a non-zero exit code: the hook fails closed.
const reason = hooks[name](args)
if (reason) {
  process.stderr.write(`Blocked by .githooks/${name}: ${reason}\n`)
  process.exitCode = 1
}
