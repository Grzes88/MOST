// Checks the author and the message of every commit of a pull request (CI, job "Agent rules"). Unlike the git hooks
// it cannot be skipped with --no-verify. CI runs the version from the base branch (docs/agents.md).
// Usage, in the repository with the commits: node check-commits.mjs <base sha> <head sha>

import { execFileSync } from 'node:child_process'
import { commitProblem } from '../../.githooks/lib/git-rules.mjs'

const [base, head] = process.argv.slice(2)
if (![base, head].every((sha) => /^[0-9a-f]{40,64}$/.test(sha ?? ''))) {
  console.error('Usage: node check-commits.mjs <base sha> <head sha> (full hashes)')
  process.exit(2)
}

// NUL-separated fields; %an and %cn ignore .mailmap, which a pull request could change.
const FORMAT = '%H%x00%an <%ae>%x00%cn <%ce>%x00%B%x00'
const fields = execFileSync('git', ['log', `--format=${FORMAT}`, `${base}..${head}`], {
  encoding: 'utf8',
  maxBuffer: 64 * 1024 * 1024,
}).split('\0')

const commits = []
for (let i = 0; i + 3 < fields.length; i += 4) {
  const [sha, author, committer, message] = fields.slice(i, i + 4)
  commits.push({ sha: sha.trim(), author, committer, message })
}

let refused = 0
for (const commit of commits) {
  const problem = commitProblem(commit)
  if (!problem) continue
  refused++
  console.error(`${commit.sha.slice(0, 10)} ${commit.message.split('\n')[0]}\n  ${problem.replaceAll('\n', '\n  ')}\n`)
}

if (refused > 0) {
  console.error(
    `${refused} of ${commits.length} commit(s) break the rules. History is not rewritten here: create a new branch ` +
      'from develop, commit the changes again and open a new pull request (docs/agents.md).',
  )
  process.exitCode = 1
} else {
  console.log(`${commits.length} commit(s) checked: authors and messages are correct.`)
}
