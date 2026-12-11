// Part of guard-shell.mjs: finds shell commands (Bash and PowerShell) that write, move or delete the agent's own
// tools: .claude/settings.json, .claude/hooks/**, .githooks/** and .mcp.json. Those change only through Edit/Write,
// which ask for consent (.claude/settings.json, "ask"). Reading them stays allowed.
// A guardrail, not a sandbox: it recognises the usual ways to write a file, not every possible one.

export const AGENT_FILES_REASON = 'Pliki narzędzi agenta zmieniaj tylko narzędziem Edit/Write (z pytaniem o zgodę).'

/** Commands that change every path they are given. */
const WRITERS = new Set([
  ...['rm', 'rmdir', 'unlink', 'mv', 'tee', 'truncate', 'shred', 'touch', 'ln', 'sponge', 'patch'],
  ...['remove-item', 'ri', 'del', 'erase', 'rd', 'move-item', 'mi', 'move', 'rename-item', 'rni', 'ren'],
  ...['set-content', 'sc', 'add-content', 'ac', 'out-file', 'clear-content', 'clc', 'tee-object', 'new-item', 'ni'],
])
/** Commands that only write their destination; the source may be a protected file. */
const COPIERS = new Set(['cp', 'copy', 'copy-item', 'cpi', 'xcopy', 'robocopy', 'rsync', 'scp', 'install'])
/** Commands that change the files they receive from a pipeline. */
const PIPE_WRITERS = new Set([
  ...['remove-item', 'ri', 'del', 'erase', 'rd', 'rm', 'rmdir', 'clear-content', 'clc'],
  ...['move-item', 'mi', 'move', 'mv', 'rename-item', 'rni', 'ren'],
])
const DOWNLOADERS = new Set(['curl', 'wget', 'invoke-webrequest', 'iwr', 'invoke-restmethod', 'irm'])
const INTERPRETERS = /^(node|bun|deno|tsx|ts-node|python[\d.]*|py|ruby|perl|php)$/
const SHELLS = new Set(['bash', 'sh', 'zsh', 'pwsh', 'powershell', 'cmd', 'eval', 'iex', 'invoke-expression'])
const LAUNCHERS = new Set([
  ...['env', 'command', 'exec', 'nohup', 'time', 'sudo', 'npx', '&', '.', '!'],
  ...['then', 'do', 'else', 'if', 'while', 'until'],
])
const CHANGE_DIRECTORY = new Set(['cd', 'chdir', 'pushd', 'set-location', 'sl', 'push-location'])

const CODE_WRITES = new RegExp(
  [
    /\b(writeFile|appendFile|copyFile|createWriteStream|truncate|unlink|rename|symlink|rm|rmdir|cp)(Sync)?\s*\(/,
    /\bopen(Sync)?\s*\([^)]*,\s*(mode\s*=\s*)?['"][^'"]*[wax+]/,
    /\b(write_text|write_bytes|copy2?|copytree|rmtree|move|remove|file_put_contents)\s*\(/,
    /\bFile\.(write|delete|rename)\b/,
    /\b(Bun\.write|Deno\.(writeTextFile|remove))\b/,
    /\b(exec|spawn|system|run|popen|call)\w*\s*\([^)]*\b(rm|mv|cp|sed|tee|Set-Content|Remove-Item)\b/,
  ]
    .map((pattern) => pattern.source)
    .join('|'),
)
const CODE_MENTIONS = /\.claude['"`\s,/()]+(settings\.json|hooks)|\.githooks|\.mcp\.json/i
const DOTNET_WRITES = /\[(System\.)?IO\.(File|Directory)(Info)?\]::(Write|Append|Delete|Move|Copy|Create|Replace|OpenWrite)/i

const slashes = (text) => text.replace(/\\(?=[\w.*$-])/g, '/')

function programName(word = '') {
  const base = word.split('/').pop() ?? ''
  return base.toLowerCase().replace(/\.(exe|cmd|bat)$/, '')
}

/** Does a path segment, possibly a glob, match the name? As in a shell, a leading `*` or `?` skips dot files. */
function segmentMatches(segment, name) {
  if (!/[*?[]/.test(segment)) return segment === name
  if (name.startsWith('.') && !segment.startsWith('.')) return false
  const source = segment
    .replace(/[.+^${}()|\\]/g, '\\$&')
    .replace(/\*+/g, '.*')
    .replace(/\?/g, '.')
  try {
    return new RegExp(`^${source}$`).test(name)
  } catch {
    return false
  }
}

function resolvePath(path, directory) {
  const absolute = /^(\/|[a-z]:|~|\$)/i.test(path) ? path : `${directory}/${path}`
  const segments = []
  for (const segment of absolute.toLowerCase().split('/')) {
    if (segment === '' || segment === '.') continue
    if (segment === '..') segments.pop()
    else segments.push(segment)
  }
  return segments
}

/** Is it .claude/settings.json, .mcp.json, .claude/hooks or .githooks (or anything in them), or the whole .claude? */
function isProtected(path, directory) {
  if (path === '') return false
  const segments = resolvePath(path, directory)
  if (segments.length > 0 && segmentMatches(segments.at(-1), '.mcp.json')) return true
  return segments.some((segment, i) => {
    if (segmentMatches(segment, '.githooks')) return true
    if (!segmentMatches(segment, '.claude')) return false
    const [first, ...rest] = segments.slice(i + 1)
    if (first === undefined || first === '**') return true
    return segmentMatches(first, 'hooks') || (rest.length === 0 && segmentMatches(first, 'settings.json'))
  })
}

/** `a{b,c}` → `ab`, `ac`. */
function expandBraces(word) {
  const match = /^(.*?)\{([^{}]*,[^{}]*)\}(.*)$/s.exec(word)
  if (!match) return [word]
  return match[2].split(',').flatMap((part) => expandBraces(match[1] + part + match[3]))
}

const pathsIn = (word) =>
  expandBraces(word)
    .flatMap((part) => [part, ...part.split(/[\s,]+/)])
    .map((part) => part.replace(/^['"]+|['"]+$/g, ''))

/** Takes out heredoc and here-string bodies: they are data, unless a shell or an interpreter reads them. */
function extractBodies(command) {
  const bodies = []
  const text = command
    .replaceAll('\r\n', '\n')
    .replace(/@(['"])\n([\s\S]*?)\n\1@/g, (_, quote, body) => {
      bodies.push({ opener: '', body })
      return `'here-string'`
    })
    .replace(
      /^(.*?)<<-?[ \t]*(['"]?)([A-Za-z_]\w*)\2([^\n]*)\n(?:([\s\S]*?)\n)?[ \t]*\3(?=[ \t]*(?:\n|\)|$))/gm,
      (_, before, quote, tag, after, body = '') => {
        bodies.push({ opener: before + after, body })
        return `${before} ${after}`
      },
    )
  return { text, bodies }
}

/** Replaces `$name` / `${name}` with values assigned in the same command (also the list of a `for` loop). */
function substituteVariables(text) {
  const values = new Map()
  const add = (name, value) => values.set(name.toLowerCase(), value.trim().replace(/^(['"])(.*)\1$/s, '$2'))
  for (const [, name, value] of text.matchAll(/(?:^|[\s;&|(])([A-Za-z_]\w*)=("[^"]*"|'[^']*'|[^\s;&|]+)/g)) add(name, value)
  for (const [, name, value] of text.matchAll(/\$([A-Za-z_]\w*)\s*=\s*("[^"]*"|'[^']*'|[^\s;|]+)/g)) add(name, value)
  for (const [, name, value] of text.matchAll(/\bfor\s+([A-Za-z_]\w*)\s+in\s+([^;\n]+)/g)) add(name, value)
  for (const [, name, value] of text.matchAll(/\bforeach\s*\(\s*\$(\w+)\s+in\s+([^)]+)\)/gi)) add(name, value)
  return text.replace(/\$\{?([A-Za-z_]\w*)\}?/g, (whole, name) => values.get(name.toLowerCase()) ?? whole)
}

/**
 * Splits a command line into simple commands with their words and redirect targets. `pipeline` is the same number for
 * commands joined by `|` or nested in a block of one.
 */
function parse(text) {
  const commands = []
  let pipeline = 0
  let words = []
  let redirects = []
  let current = null
  let redirecting = false
  let literalBraces = 0

  const endWord = () => {
    if (current === null) return
    if (redirecting) redirects.push(current)
    else words.push(current)
    current = null
    redirecting = false
  }
  const endCommand = () => {
    endWord()
    redirecting = false
    if (words.length > 0 || redirects.length > 0) commands.push({ words, redirects, pipeline })
    words = []
    redirects = []
  }

  for (let i = 0; i < text.length; i++) {
    const ch = text[i]
    const next = text[i + 1]
    if (ch === '"' || ch === "'") {
      current ??= ''
      for (i++; i < text.length && text[i] !== ch; i++) {
        if (ch === '"' && (text[i] === '\\' || text[i] === '`') && i + 1 < text.length) i++
        current += text[i]
      }
    } else if ((ch === '\\' || ch === '`') && next === '\n') {
      i++
    } else if (ch === '\\' && next !== undefined) {
      current = (current ?? '') + next
      i++
    } else if (ch === '>') {
      // `2>` and `&>`: the digit is a file descriptor, not a word.
      if (current !== null && /^[\d*]$/.test(current)) current = null
      endWord()
      while (text[i + 1] === '>' || text[i + 1] === '|' || text[i + 1] === '&') i++
      redirecting = true
    } else if (ch === '&' && next === '>') {
      endWord()
    } else if (ch === '\n' || ch === ';' || ch === '&' || ch === '|') {
      const pipe = ch === '|' && next !== '|'
      // PowerShell's call operator: `& program`.
      if (ch === '&' && next !== '&' && current === null && words.length === 0) continue
      endCommand()
      if (next === ch) i++
      if (!pipe) pipeline++
    } else if (ch === '(' || ch === ')' || ch === '`') {
      endCommand()
    } else if (ch === '{' && current !== null) {
      literalBraces++
      current += ch
    } else if (ch === '}' && literalBraces > 0) {
      literalBraces--
      current += ch
    } else if (ch === '{' || ch === '}') {
      endCommand()
    } else if (/\s/.test(ch)) {
      endWord()
    } else {
      current = (current ?? '') + ch
    }
  }
  endCommand()
  return commands
}

/** Skips `VAR=value` and launchers; returns the words from the program on. */
function fromProgram(words) {
  let i = 0
  while (i < words.length && (/^[A-Za-z_]\w*=/.test(words[i]) || LAUNCHERS.has(words[i].toLowerCase()))) i++
  return words.slice(i)
}

/** Value of an option given as `-o value`, `--output value`, `--output=value` or `-Path:value`. */
function optionValue(args, names) {
  for (let i = 0; i < args.length; i++) {
    const [, name, value] = /^(--?[A-Za-z][\w-]*)(?:[=:](.*))?$/s.exec(args[i]) ?? []
    if (name && names.includes(name.toLowerCase())) return value ?? args[i + 1] ?? ''
  }
  return undefined
}

/** Arguments that can be paths: option values given with `=` or `:` count, the text of `-Value` does not. */
function pathArguments(args) {
  const result = []
  for (let i = 0; i < args.length; i++) {
    const [, name, value] = /^(--?[A-Za-z][\w-]*)(?:[=:](.*))?$/s.exec(args[i]) ?? []
    if (!name) {
      result.push(args[i])
    } else if (['-value', '-inputobject', '-encoding', '-itemtype'].includes(name.toLowerCase())) {
      if (value === undefined) i++
    } else if (value !== undefined) {
      result.push(value)
    }
  }
  return result
}

/** Does an interpreter run code that writes a protected file? The code is inline, on stdin or in a script file. */
function interpreterWrites(args, directory, command, bodies, context) {
  const isPath = (word) => pathsIn(word).some((path) => isProtected(path, directory))
  let code
  let i = 0
  for (; i < args.length && code === undefined; i++) {
    if (/^(-e|-c|-p|-pe|-r|--eval|--print)$/.test(args[i])) code = args[i + 1] ?? ''
    else if (/^--(eval|print)=/.test(args[i])) code = args[i]
    else if (/^(--require|--import|-m)$/.test(args[i])) i++
    else if (args[i] === '-') code = command
    else if (!args[i].startsWith('-')) {
      // The hooks and their tests are themselves protected, so running them is safe.
      if (isProtected(args[i], directory)) return false
      const path = /^(\/|[a-z]:)/i.test(args[i]) ? args[i] : `${directory}/${args[i]}`
      try {
        // `/c/x` (Git Bash) and `/c:/x` (after cd) are `c:/x` for Node on Windows.
        code = context.readFile(path.replace(/^\/([a-z]):?\//i, '$1:/'))
      } catch {
        // Perhaps written by this very command (cat > fix.mjs <<EOF …; node fix.mjs).
        code = bodies.map(({ body }) => body).join('\n')
      }
    }
  }
  code ??= command
  if (!CODE_WRITES.test(code)) return false
  return CODE_MENTIONS.test(slashes(code).replaceAll('\\', '/')) || args.slice(i).some(isPath) || isProtected('.', directory)
}

function gitWrites(args, directory) {
  let base = directory
  let i = 0
  for (; i < args.length && args[i].startsWith('-'); i++) {
    if (args[i] === '-C') base = `/${resolvePath(args[i + 1] ?? '', directory).join('/')}`
    if (['-C', '-c', '--git-dir', '--work-tree'].includes(args[i])) i++
  }
  const [subcommand, ...rest] = args.slice(i)
  if (!['checkout', 'restore', 'rm', 'mv', 'clean'].includes(subcommand)) return false
  const has = (...flags) => rest.some((arg) => flags.includes(arg))
  // Unstaging leaves the file alone.
  if (subcommand === 'restore' && has('--staged', '-S') && !has('--worktree', '-W')) return false
  return rest
    .filter((arg) => !arg.startsWith('-'))
    .some((arg) => pathsIn(arg.replace(/^:(\/|\([^)]*\))/, '')).some((path) => isProtected(path, base)))
}

/**
 * Does the command write, move or delete the agent's own tools?
 * @param {string} command
 * @param {{ cwd: string, readFile: (path: string) => string }} context
 */
export function writesAgentFiles(command, context, startDirectory = slashes(context.cwd), depth = 0) {
  if (depth > 4) return false
  const { text: withoutBodies, bodies } = extractBodies(command)
  const text = substituteVariables(slashes(withoutBodies))
  const nested = (code, directory) => writesAgentFiles(code, context, directory, depth + 1)

  if (DOTNET_WRITES.test(text) && CODE_MENTIONS.test(text)) return true

  let directory = startDirectory
  let pipeline = -1
  let pipedPath = false
  const isPath = (word) => pathsIn(word).some((path) => isProtected(path, directory))

  for (const { opener, body } of bodies) {
    if (parse(opener).some(({ words }) => SHELLS.has(programName(fromProgram(words)[0]))) && nested(body, directory)) {
      return true
    }
  }

  for (const part of parse(text)) {
    if (part.pipeline !== pipeline) {
      pipeline = part.pipeline
      pipedPath = false
    }
    if (part.redirects.some(isPath)) return true

    for (const word of part.words) {
      const substitution = /\$\(([\s\S]*)\)/.exec(word)
      if (substitution && nested(substitution[1], directory)) return true
    }

    const words = fromProgram(part.words)
    const name = programName(words[0])
    const args = words.slice(1)
    const paths = pathArguments(args)

    if (CHANGE_DIRECTORY.has(name)) {
      if (paths.length > 0) directory = `/${resolvePath(paths[0], directory).join('/')}`
      continue
    }
    if (SHELLS.has(name)) {
      const flag = args.findIndex((arg) => /^(-[a-z]*c|\/c|-command|-commandwithargs)$/i.test(arg))
      const inline = name === 'eval' || name === 'iex' || name === 'invoke-expression' ? args : flag < 0 ? [] : args.slice(flag + 1)
      const code = inline.length > 1 && !/\s/.test(inline[0]) ? inline.join(' ') : (inline[0] ?? '')
      if (code && nested(code, directory)) return true
    }
    if (WRITERS.has(name) && paths.some(isPath)) return true
    if (COPIERS.has(name)) {
      const target = optionValue(args, ['-t', '--target-directory', '-destination']) ?? (paths.length > 1 ? paths.at(-1) : '')
      if (isPath(target)) return true
    }
    if (PIPE_WRITERS.has(name) && pipedPath) {
      const positional = args.filter((arg) => !arg.startsWith('-'))
      if (/^(move|mi$|ren|rni)/.test(name) || positional.length === 0 || args.some((arg) => arg.includes('$_'))) return true
    }
    if (name === 'xargs' && (pipedPath || paths.some(isPath))) {
      if (args.some((arg) => WRITERS.has(programName(arg)) || COPIERS.has(programName(arg)) || /^(sed|perl)$/.test(arg))) return true
    }
    if (name === 'find' && paths.some(isPath)) {
      const runs = args.findIndex((arg) => /^-(exec|execdir|ok|okdir)$/.test(arg))
      const program = runs < 0 ? '' : programName(args[runs + 1])
      if (args.includes('-delete') || WRITERS.has(program) || program === 'sed' || program === 'perl') return true
    }
    if (/^(sed|perl|gsed)$/.test(name) && args.some((arg) => /^(-[a-zA-Z]*i|--in-place)/.test(arg)) && paths.some(isPath)) {
      return true
    }
    if (/^g?awk$/.test(name) && args.includes('inplace') && paths.some(isPath)) return true
    if (name === 'dd' && args.some((arg) => arg.startsWith('of=') && isPath(arg.slice(3)))) return true
    if (DOWNLOADERS.has(name) && args.some((arg, i) => /^-(o|O)$/.test(arg) && isPath(args[i + 1] ?? ''))) return true
    if (isPath(optionValue(args, ['--output', '--output-document', '-outfile']) ?? '')) return true
    // Formatters: prettier --write, eslint --fix.
    if (args.some((arg) => arg === '--write' || arg === '--fix') && paths.some(isPath)) return true
    if (name === 'git' && gitWrites(args, directory)) return true
    if (INTERPRETERS.test(name) && interpreterWrites(args, directory, command, bodies, context)) return true

    pipedPath ||= paths.some(isPath)
  }
  return false
}
