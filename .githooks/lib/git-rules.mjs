// The repository's git rules (AGENTS.md, "Gałęzie, commity i pull requesty") in one place. Used by:
// - the git hooks (.githooks/*, any tool and any person),
// - the Claude Code hook (.claude/hooks/guard-shell.mjs),
// - CI (scripts/agents/check-commits.mjs, job "Agent rules").
// Pure functions without dependencies: the callers read git and print the reasons.

const AUTHOR_NAME = 'Grzegorz Bączek'
const AUTHOR_EMAIL = '98987181+Grzes88@users.noreply.github.com'

export const REQUIRED_AUTHOR = `${AUTHOR_NAME} <${AUTHOR_EMAIL}>`
export const PROTECTED_BRANCHES = ['develop', 'master']

export const AUTHOR_HELP =
  'Set it in this repository:\n' +
  `  git config user.name "${AUTHOR_NAME}"\n` +
  `  git config user.email "${AUTHOR_EMAIL}"`

/** Commits made by GitHub itself: squash merges, merge commits, "Update branch", Dependabot. */
const GITHUB_COMMITTER = 'GitHub <noreply@github.com>'
/** The same person in commits made in the GitHub UI: GitHub uses the login as the name. */
const GITHUB_UI_AUTHOR = `Grzes88 <${AUTHOR_EMAIL}>`
const DEPENDABOT_AUTHOR = 'dependabot[bot] <49699333+dependabot[bot]@users.noreply.github.com>'

// Names that are also first names (Devin, Jules) are matched by the tool's e-mail or full name only.
const AI_TOOLS =
  /claude|anthropic|codex|openai|chatgpt|\bgpt-|gemini|antigravity|\bcursor(agent)?\b|copilot|\baider\b|opencode|windsurf|devin-ai|google-labs-jules/i

/** Drops the date (`git var GIT_AUTHOR_IDENT`) and repeated spaces. */
export const normalizeIdent = (ident) => ident.trim().replace(/\s+\d+\s+[+-]\d{4}$/, '').replace(/\s+/g, ' ')

/** The reason why this person may not author a commit, or null. */
export function authorProblem(ident) {
  const author = normalizeIdent(ident)
  if (author === REQUIRED_AUTHOR) return null
  return `Commits in this repository are authored only as "${REQUIRED_AUTHOR}", not "${author}".\n${AUTHOR_HELP}`
}

/** The reason why a commit message is refused (a line crediting an AI tool), or null. */
export function messageProblem(message) {
  for (const line of message.split(/\r?\n/)) {
    const coAuthor = /co-authored-by:(.*)/i.exec(line)
    if (coAuthor && AI_TOOLS.test(coAuthor[1])) {
      return trailerReason('"Co-Authored-By: <AI tool>"')
    }
    const generated = /generated (with|by)\b(.*)/i.exec(line)
    const opensLine = /^[^\p{L}\p{N}]*generated with\b/iu.test(line)
    if (generated && (opensLine || AI_TOOLS.test(generated[2]))) {
      return trailerReason('"Generated with <AI tool>"')
    }
  }
  return null
}

const trailerReason = (label) =>
  `Commit messages in this repository carry no ${label} lines (AGENTS.md, commits). Remove it from the message.`

/** The message as git will store it: without comments and the diff shown by `git commit --verbose`. */
export function withoutComments(message) {
  const [text] = message.split(/^# -+ >8 -+$/m)
  return text
    .split(/\r?\n/)
    .filter((line) => !line.startsWith('#'))
    .join('\n')
}

export const branchName = (ref) => ref.replace(/^refs\/heads\//, '')

/** The reason why a push to this branch is refused, or null. */
export function branchProblem(ref) {
  const branch = branchName(ref)
  if (!PROTECTED_BRANCHES.includes(branch)) return null
  return `Never push to ${branch} (AGENTS.md): push your feature branch and open a pull request.`
}

export const FORCE_REASON =
  'Force pushes are not allowed (AGENTS.md). Push a new commit instead of rewriting history.'

const isZero = (sha) => /^0+$/.test(sha)

/**
 * The reason why a push is refused, or null. Git does not tell the pre-push hook about --force or "+refspec", so a
 * forced push is recognised by its effect: the remote commit is not an ancestor of the pushed one.
 * @param {string} input lines `<local ref> <local sha> <remote ref> <remote sha>` from git
 * @param {{ hasCommit: (sha: string) => boolean, isAncestor: (older: string, newer: string) => boolean }} git
 */
export function pushProblem(input, git) {
  for (const line of input.split(/\r?\n/)) {
    if (line.trim() === '') continue
    const [, localSha, remoteRef, remoteSha] = line.trim().split(/\s+/)
    if (!localSha || !remoteRef || !remoteSha) return `Cannot read what is being pushed: "${line}".`

    const problem = branchProblem(remoteRef)
    if (problem) return problem
    // A new ref, or deleting one's own branch.
    if (isZero(remoteSha) || isZero(localSha)) continue
    if (remoteRef.startsWith('refs/tags/')) return `${FORCE_REASON} The tag ${remoteRef.slice(10)} already exists.`
    if (!git.hasCommit(remoteSha)) {
      return `${branchName(remoteRef)} has commits on the remote that are not here. Run git fetch and integrate them first.`
    }
    if (!git.isAncestor(remoteSha, localSha)) return FORCE_REASON
  }
  return null
}

/**
 * The reason why a commit of a pull request is refused, or null.
 * @param {{ author: string, committer: string, message: string }} commit
 */
export function commitProblem({ author, committer, message }) {
  const madeByGitHub = normalizeIdent(committer) === GITHUB_COMMITTER
  const ident = normalizeIdent(author)
  // Dependabot quotes the release notes of other projects, so its message is not checked.
  if (madeByGitHub && ident === DEPENDABOT_AUTHOR) return null
  if (!(madeByGitHub && ident === GITHUB_UI_AUTHOR)) {
    const problem = authorProblem(ident)
    if (problem) return problem
  }
  return messageProblem(message)
}
