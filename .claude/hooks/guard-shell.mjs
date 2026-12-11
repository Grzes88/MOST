#!/usr/bin/env node
// PreToolUse hook (Bash and PowerShell): refuses shell commands that break the repository's rules (CLAUDE.md,
// "Gałęzie, commity i pull requesty" and "Narzędzia agenta"). Exit code 2 with the reason on stderr blocks the
// call; it works whether Claude Code runs hooks through Git Bash or PowerShell.
// The checks are a guardrail for the agent, not a security boundary: GitHub rulesets protect develop and master.

import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { isAbsolute, resolve } from 'node:path'
import { pathToFileURL } from 'node:url'
import { AGENT_FILES_REASON, writesAgentFiles } from './agent-files.mjs'

export const REQUIRED_AUTHOR = 'Grzegorz Bączek <98987181+Grzes88@users.noreply.github.com>'
export const PROTECTED_BRANCHES = ['develop', 'master']
/** The label that lets the agent take an issue; only a person sets it, in the GitHub UI. */
export const HUMAN_LABEL = 'gotowe'

const AUTHOR_HELP =
  'Set it in this repository:\n' +
  '  git config user.name "Grzegorz Bączek"\n' +
  '  git config user.email "98987181+Grzes88@users.noreply.github.com"'

const SHELLS = new Set(['bash', 'sh', 'zsh', 'pwsh', 'powershell', 'cmd'])
const SHELL_COMMAND_FLAGS = new Set(['-c', '/c', '-command', '-c', '-commandwithargs'])

// git options that take a value as the next token (before the subcommand).
const GIT_GLOBAL_WITH_VALUE = new Set(['-C', '-c', '--git-dir', '--work-tree', '--namespace', '--exec-path'])

/**
 * Splits a command line into tokens: whitespace separates, quotes group, and the control operators
 * (&&, ||, ;, |, &, newline) become separate tokens. Good enough for commands an agent writes.
 */
export function tokenize(command) {
  const tokens = []
  let current = ''
  let quote = null
  let hasToken = false
  const push = () => {
    if (hasToken) tokens.push(current)
    current = ''
    hasToken = false
  }

  for (let i = 0; i < command.length; i++) {
    const ch = command[i]
    if (quote) {
      if (ch === quote) {
        quote = null
      } else if (ch === '\\' && quote === '"' && i + 1 < command.length && '"\\$`'.includes(command[i + 1])) {
        current += command[++i]
      } else {
        current += ch
      }
      continue
    }
    if (ch === '"' || ch === "'") {
      quote = ch
      hasToken = true
      continue
    }
    if (ch === '\\' && i + 1 < command.length && command[i + 1] !== '\n') {
      current += command[++i]
      hasToken = true
      continue
    }
    if (ch === '\n' || ch === ';') {
      push()
      tokens.push({ op: ch })
      continue
    }
    if (ch === '&' || ch === '|') {
      push()
      if (command[i + 1] === ch) i++
      tokens.push({ op: ch })
      continue
    }
    if (ch === '(' || ch === ')' || ch === '{' || ch === '}') {
      push()
      continue
    }
    if (/\s/.test(ch)) {
      push()
      continue
    }
    current += ch
    hasToken = true
  }
  push()
  return tokens
}

/** Simple commands (lists of words) of a command line, including commands passed to `bash -c "…"` and the like. */
export function simpleCommands(command, depth = 0) {
  const result = []
  let words = []
  const flush = () => {
    if (words.length > 0) result.push(words)
    words = []
  }
  for (const token of tokenize(command)) {
    if (typeof token === 'object') flush()
    else words.push(token)
  }
  flush()

  if (depth < 3) {
    for (const words of [...result]) {
      const name = programName(words[0])
      if (!SHELLS.has(name)) continue
      for (let i = 1; i < words.length - 1; i++) {
        if (SHELL_COMMAND_FLAGS.has(words[i].toLowerCase())) {
          result.push(...simpleCommands(words[i + 1], depth + 1))
        }
      }
    }
  }
  return result
}

function programName(word = '') {
  const base = word.replace(/\\/g, '/').split('/').pop() ?? ''
  return base.toLowerCase().replace(/\.(exe|cmd|bat)$/, '')
}

/** Skips `VAR=value` prefixes and `env`/`command`/`&` launchers; returns the words from the program on. */
function withoutPrefixes(words) {
  let i = 0
  while (i < words.length) {
    const word = words[i]
    if (/^[A-Za-z_][A-Za-z0-9_]*=/.test(word) || /^\$env:[A-Za-z_]/i.test(word)) {
      i++
    } else if (['env', 'command', 'exec', 'nohup', 'time', '&', 'sudo'].includes(word)) {
      i++
    } else {
      break
    }
  }
  return words.slice(i)
}

/** A git invocation: its global options and the subcommand with its arguments. */
export function parseGit(words) {
  const rest = withoutPrefixes(words)
  if (programName(rest[0]) !== 'git') return null

  const globals = []
  let i = 1
  while (i < rest.length && rest[i].startsWith('-')) {
    const option = rest[i]
    const name = option.split('=')[0]
    if (GIT_GLOBAL_WITH_VALUE.has(name) && !option.includes('=')) {
      globals.push(option, rest[i + 1] ?? '')
      i += 2
    } else {
      globals.push(option)
      i++
    }
  }
  return { globals, subcommand: rest[i], args: rest.slice(i + 1) }
}

function isGh(words) {
  const rest = withoutPrefixes(words)
  return programName(rest[0]) === 'gh' ? rest.slice(1) : null
}

const normalizeIdent = (ident) => ident.trim().replace(/\s+\d+\s+[+-]\d{4}$/, '').replace(/\s+/g, ' ')

/** Value of `--name=value` / `--name value` / `-x value` among args, or undefined. */
function optionValue(args, longName, shortName) {
  for (let i = 0; i < args.length; i++) {
    const arg = args[i]
    if (arg === `--${longName}` || (shortName && arg === `-${shortName}`)) return args[i + 1]
    if (arg.startsWith(`--${longName}=`)) return arg.slice(longName.length + 3)
  }
  return undefined
}

/** `-c user.name=…` / `-c user.email=…` given to git itself. */
function configOverrides(globals) {
  const overrides = {}
  for (let i = 0; i < globals.length; i++) {
    if (globals[i] === '-c') {
      const [key, ...value] = (globals[i + 1] ?? '').split('=')
      overrides[key.toLowerCase()] = value.join('=')
    }
  }
  return overrides
}

/** `-C <dir>` given to git: the directory git runs in, relative to the hook's cwd. */
function gitDirectory(globals, cwd) {
  const index = globals.lastIndexOf('-C')
  if (index < 0) return cwd
  const dir = globals[index + 1] ?? ''
  return isAbsolute(dir) ? dir : resolve(cwd, dir)
}

/** Environment assignments before the program (`GIT_AUTHOR_NAME=… git commit`). */
function envPrefixes(words) {
  const env = {}
  for (const word of words) {
    const match = /^([A-Za-z_][A-Za-z0-9_]*)=(.*)$/s.exec(word)
    if (!match) break
    env[match[1]] = match[2]
  }
  return env
}

const FORBIDDEN_TRAILERS = [
  { pattern: /co-authored-by:[^\n]*claude/i, label: '"Co-Authored-By: … Claude"' },
  { pattern: /generated with/i, label: '"Generated with …"' },
]

function checkCommit(git, words, command, context) {
  const { args, globals } = git

  if (args.includes('--no-verify') || args.some((a) => /^-[a-zA-Z]*n[a-zA-Z]*$/.test(a) && !a.startsWith('--'))) {
    return 'Commits must run the repository hooks: drop --no-verify / -n.'
  }

  // The message: -m/-F values, or anything in the command line (heredocs, $(cat <<EOF …)).
  const messageFile = optionValue(args, 'file', 'F')
  let fileText = ''
  if (messageFile && messageFile !== '-') {
    try {
      fileText = context.readFile(isAbsolute(messageFile) ? messageFile : resolve(gitDirectory(globals, context.cwd), messageFile))
    } catch {
      fileText = ''
    }
  }
  for (const { pattern, label } of FORBIDDEN_TRAILERS) {
    if (pattern.test(command) || pattern.test(fileText)) {
      return `Commit messages in this repository carry no ${label} lines (CLAUDE.md, commits). Remove it from the message.`
    }
  }

  const explicitAuthor = optionValue(args, 'author')
  let author
  if (explicitAuthor !== undefined) {
    author = explicitAuthor
  } else {
    const overrides = configOverrides(globals)
    const env = envPrefixes(words)
    let resolved
    try {
      resolved = context.authorIdent(gitDirectory(globals, context.cwd))
    } catch {
      return `Could not determine the commit author (git var GIT_AUTHOR_IDENT failed). The author must be "${REQUIRED_AUTHOR}".\n${AUTHOR_HELP}`
    }
    const match = /^(.*?)\s*<([^>]*)>/.exec(normalizeIdent(resolved)) ?? []
    const name = env.GIT_AUTHOR_NAME ?? overrides['user.name'] ?? match[1] ?? ''
    const email = env.GIT_AUTHOR_EMAIL ?? overrides['user.email'] ?? match[2] ?? ''
    author = `${name} <${email}>`
  }

  if (normalizeIdent(author) !== REQUIRED_AUTHOR) {
    return `Commits in this repository are authored only as "${REQUIRED_AUTHOR}", not "${normalizeIdent(author)}".\n${AUTHOR_HELP}`
  }
  return null
}

const PUSH_OPTIONS_WITH_VALUE = new Set(['--repo', '--receive-pack', '--exec', '-o', '--push-option', '--signed'])

function refName(ref) {
  return ref.replace(/^refs\/heads\//, '')
}

function checkPush(git, context) {
  const { args, globals } = git

  if (args.includes('--no-verify')) {
    return 'Pushes must run the repository hooks: drop --no-verify.'
  }
  const forced = args.some(
    (a) =>
      a === '--force' ||
      a.startsWith('--force-with-lease') ||
      a === '--force-if-includes' ||
      (/^-[a-zA-Z]+$/.test(a) && a.includes('f')),
  )
  if (forced) {
    return 'Force pushes are not allowed (CLAUDE.md). Push a new commit instead of rewriting history.'
  }
  if (args.includes('--mirror') || args.includes('--all')) {
    return 'git push --all / --mirror would push develop and master; push only your own branch.'
  }

  const positional = []
  for (let i = 0; i < args.length; i++) {
    const arg = args[i]
    if (arg.startsWith('-')) {
      if (PUSH_OPTIONS_WITH_VALUE.has(arg)) i++
      continue
    }
    positional.push(arg)
  }
  const refspecs = positional.slice(1)

  if (refspecs.some((r) => r.startsWith('+'))) {
    return 'Force pushes ("+refspec") are not allowed (CLAUDE.md).'
  }

  let targets
  if (refspecs.length === 0) {
    let branch = ''
    try {
      branch = context.currentBranch(gitDirectory(globals, context.cwd))
    } catch {
      branch = ''
    }
    targets = [branch]
  } else {
    targets = refspecs.map((spec) => {
      const destination = spec.includes(':') ? spec.slice(spec.lastIndexOf(':') + 1) : spec
      if (destination === 'HEAD' || destination === '@') {
        try {
          return context.currentBranch(gitDirectory(globals, context.cwd))
        } catch {
          return destination
        }
      }
      return refName(destination)
    })
  }

  const protectedTarget = targets.find((t) => PROTECTED_BRANCHES.includes(refName(t)))
  if (protectedTarget) {
    return `Never push to ${refName(protectedTarget)} (CLAUDE.md): push your feature branch and open a pull request.`
  }
  return null
}

const LABEL_REASON =
  `The "${HUMAN_LABEL}" label is set only by a person in the GitHub UI (CLAUDE.md, "Planowanie pracy"), not by the agent.`
const UNVERIFIABLE_LABEL_REASON =
  `Cannot check which labels this command sets. Write label names literally; "${HUMAN_LABEL}" is set only by a person.`

const mentionsHumanLabel = (text) => text.toLowerCase().includes(HUMAN_LABEL)

/** Every value of an option: `--name value`, `--name=value`, `-x value`, `-xvalue`, `-x=value`. */
function optionValues(args, longNames, shortNames = []) {
  const values = []
  for (let i = 0; i < args.length; i++) {
    const arg = args[i]
    const long = longNames.find((name) => arg === `--${name}` || arg.startsWith(`--${name}=`))
    const short = shortNames.find((name) => arg.startsWith(`-${name}`) && !arg.startsWith('--'))
    if (long) values.push(arg.includes('=') ? arg.slice(arg.indexOf('=') + 1) : (args[++i] ?? ''))
    else if (short) values.push(arg.length > 2 ? arg.slice(2).replace(/^=/, '') : (args[++i] ?? ''))
  }
  return values
}

/** gh arguments without `-R <repo>` / `--repo <repo>`, which may stand before the subcommand. */
function withoutRepo(args) {
  const rest = []
  for (let i = 0; i < args.length; i++) {
    if (args[i] === '-R' || args[i] === '--repo') i++
    else if (!args[i].startsWith('--repo=') && !/^-R./.test(args[i])) rest.push(args[i])
  }
  return rest
}

function checkLabelValues(values) {
  const names = values.flatMap((value) => value.split(',')).map((name) => name.trim().toLowerCase())
  if (names.includes(HUMAN_LABEL)) return LABEL_REASON
  return names.some((name) => /[$`]/.test(name)) ? UNVERIFIABLE_LABEL_REASON : null
}

/** `gh api` calls that write labels; reads (GET) and comments are not affected. */
function checkApiLabels(args, command, context) {
  const fields = optionValues(args, ['field', 'raw-field'], ['f', 'F'])
  const inputs = optionValues(args, ['input'])
  const method = optionValues(args, ['method'], ['X'])[0]?.toUpperCase()
  if (method === 'GET' || (!method && fields.length === 0 && inputs.length === 0)) return null

  const texts = inputs.map((file) => {
    if (file === '-') return command
    try {
      return context.readFile(isAbsolute(file) ? file : resolve(context.cwd, file))
    } catch {
      return null
    }
  })

  if (args.includes('graphql')) {
    // GraphQL sets labels by node id, so the name is not in the command: refuse every label mutation.
    if (texts.includes(null)) return UNVERIFIABLE_LABEL_REASON
    const sent = [...fields, ...texts].join('\n')
    if (/addLabelsToLabelable|labelIds/.test(sent)) return UNVERIFIABLE_LABEL_REASON
    return /(create|update|delete)Label\b/.test(sent) && mentionsHumanLabel(sent) ? LABEL_REASON : null
  }

  const path = args.find((arg) => /(^|\/)(labels|issues)(\/|\?|$)/.test(arg) && !arg.startsWith('-')) ?? ''
  if (path === '' || /\/comments(\/|\?|$)/.test(path)) return null
  if (texts.includes(null)) return UNVERIFIABLE_LABEL_REASON
  const labels = /(^|\/)labels(\/|\?|$)/.test(path)
    ? [path, ...fields]
    : fields.filter((field) => field.toLowerCase().startsWith('labels'))
  if ([...labels, ...texts].some(mentionsHumanLabel)) return LABEL_REASON
  return labels.some((value) => /[$`]/.test(value.slice(value.indexOf('=') + 1)) && value !== path)
    ? UNVERIFIABLE_LABEL_REASON
    : null
}

function checkHumanLabel(gh, command, context) {
  const [group, action, ...args] = withoutRepo(gh)
  if ((group === 'issue' || group === 'pr') && ['create', 'new', 'edit'].includes(action)) {
    return checkLabelValues(optionValues(args, ['label', 'add-label'], ['l']))
  }
  if (group === 'label' && action !== 'list' && action !== 'ls') {
    return args.some(mentionsHumanLabel) ? LABEL_REASON : null
  }
  if (group === 'api') return checkApiLabels([action ?? '', ...args], command, context)
  return null
}

/**
 * The reason a command is refused, or null when it may run.
 * @param {string} command
 * @param {{ cwd: string, authorIdent: (dir: string) => string, currentBranch: (dir: string) => string, readFile: (path: string) => string }} context
 */
export function checkCommand(command, context) {
  if (writesAgentFiles(command, context)) return AGENT_FILES_REASON

  for (const words of simpleCommands(command)) {
    const gh = isGh(words)
    if (gh && gh[0] === 'pr' && gh[1] === 'merge') {
      return 'Pull requests are merged by Grzegorz, not by the agent: do not run gh pr merge.'
    }
    if (gh) {
      const reason = checkHumanLabel(gh, command, context)
      if (reason) return reason
    }

    const git = parseGit(words)
    if (!git) continue
    if (git.globals.includes('--no-verify')) {
      return 'Git commands must run the repository hooks: drop --no-verify.'
    }
    if (git.subcommand === 'commit') {
      const reason = checkCommit(git, words, command, context)
      if (reason) return reason
    } else if (git.subcommand === 'push') {
      const reason = checkPush(git, context)
      if (reason) return reason
    } else if (git.args.includes('--no-verify')) {
      return 'Git commands must run the repository hooks: drop --no-verify.'
    }
  }
  return null
}

export function gitContext(cwd) {
  const run = (dir, args) =>
    execFileSync('git', args, { cwd: dir, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim()
  return {
    cwd,
    authorIdent: (dir) => run(dir, ['var', 'GIT_AUTHOR_IDENT']),
    currentBranch: (dir) => run(dir, ['branch', '--show-current']),
    readFile: (path) => readFileSync(path, 'utf8'),
  }
}

function block(reason) {
  process.stderr.write(`Blocked by .claude/hooks/guard-shell.mjs: ${reason}\n`)
  process.exit(2)
}

// Fails closed: input the hook cannot read is blocked explicitly (exit 2). A crash, a missing Node or a timeout is
// blocked by "onFailure": "block" in .claude/settings.json.
async function main() {
  let input = ''
  for await (const chunk of process.stdin) input += chunk
  let payload
  try {
    payload = JSON.parse(input)
  } catch {
    block('the hook input is not valid JSON, so the command cannot be checked.')
  }
  const command = payload?.tool_input?.command
  if (typeof command !== 'string' || command.trim().length === 0) {
    block('the hook input has no command (tool_input.command), so it cannot be checked.')
  }

  const cwd = payload.cwd || process.env.CLAUDE_PROJECT_DIR || process.cwd()
  const reason = checkCommand(command, gitContext(cwd))
  if (reason) block(reason)
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  await main()
}
