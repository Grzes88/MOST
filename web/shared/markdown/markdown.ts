// The Markdown of MOST: "O blogu" and the privacy policy of a blog (spec 006), shown in the panel preview and on the
// blog. A small, safe subset, parsed to a tree that is rendered with Vue's h() (render.ts) — never to an HTML string
// and never through v-html. Pure TypeScript, no Vue: the panel and the blog share it.
//
// Supported (the cheat sheet in the panel lists the same, test/unit/markdown.test.ts pins it):
//   # Heading / ## Heading      → section heading (h2)       ### Subheading → h3
//   **bold**  *italic*  _italic_
//   [text](https://…)           → link, external: rel="nofollow noopener noreferrer"
//   [text](mailto:…)            → e-mail link
//   - item / * item             → bulleted list              1. item → numbered list
//   empty line                  → new paragraph               a single line break stays a line break
//   \*                          → the character itself (escape)
// Everything else is plain text: raw HTML (<script>, <img onerror>) is shown as typed, and a link to anything but
// https: or mailto: (javascript:, data:, vbscript:, http:, relative or scheme-less addresses, entities) keeps only
// its text.

export type MarkdownInline =
  | { type: 'text'; text: string }
  | { type: 'strong'; children: MarkdownInline[] }
  | { type: 'em'; children: MarkdownInline[] }
  | { type: 'link'; href: string; external: boolean; children: MarkdownInline[] }
  | { type: 'break' }

export type MarkdownBlock =
  | { type: 'heading'; level: 2 | 3; children: MarkdownInline[] }
  | { type: 'paragraph'; children: MarkdownInline[] }
  | { type: 'list'; ordered: boolean; start: number; items: MarkdownInline[][] }

/** The rel of every https link: the blog does not vouch for it and does not pass the reader's page on. */
export const externalLinkRel = 'nofollow noopener noreferrer'

/** Emphasis inside emphasis deeper than this is plain text (bounded recursion for any input). */
const MAX_DEPTH = 4

const HEADING = /^(#{1,3})[ \t]+/
const BULLET = /^[-*][ \t]+(.*)$/
const NUMBERED = /^(\d{1,9})[.)][ \t]+(.*)$/
const CONTINUATION = /^(?: {2,}|\t)(.*)$/
const ESCAPABLE = new Set('\\`*_[]()#+-.!>~|{}'.split(''))

/** The address of a link, or null when it may not be one: only absolute https: and mailto:. */
export function safeHref(raw: string): { href: string; external: boolean } | null {
  // Whitespace, control characters, quotes and angle brackets never belong in an address we write ourselves.
  // eslint-disable-next-line no-control-regex
  if (raw.length === 0 || raw.length > 2048 || /[\s\u0000-\u001f\u007f"'<>`\\]/.test(raw)) {
    return null
  }
  const https = /^https:\/\//i.test(raw)
  const mailto = /^mailto:[^/]/i.test(raw)
  if (!https && !mailto) {
    return null
  }
  let url: URL
  try {
    url = new URL(raw)
  } catch {
    return null
  }
  if (https) {
    return url.protocol === 'https:' &&
      url.hostname !== '' &&
      url.username === '' &&
      url.password === ''
      ? { href: url.href, external: true }
      : null
  }
  return url.protocol === 'mailto:' && url.pathname.includes('@')
    ? { href: url.href, external: false }
    : null
}

/** Parses Markdown source into blocks. Any input gives a result (never throws), in linear-ish time. */
export function parseMarkdown(source: string): MarkdownBlock[] {
  const lines = source.replace(/\r\n?/g, '\n').split('\n')
  const blocks: MarkdownBlock[] = []
  let paragraph: string[] = []
  let list: { ordered: boolean; start: number; items: string[] } | null = null

  const flushParagraph = (): void => {
    if (paragraph.length > 0) {
      blocks.push({ type: 'paragraph', children: parseLines(paragraph) })
      paragraph = []
    }
  }
  const flushList = (): void => {
    if (list) {
      blocks.push({
        type: 'list',
        ordered: list.ordered,
        start: list.start,
        items: list.items.map((item) => parseInline(item)),
      })
      list = null
    }
  }

  for (const line of lines) {
    if (line.trim() === '') {
      flushParagraph()
      flushList()
      continue
    }

    const heading = HEADING.exec(line)
    if (heading) {
      // A closing "###" is optional (string operations, not a regex: no backtracking on long lines).
      let title = line.slice(heading[0].length).trimEnd()
      let closing = 0
      while (closing < title.length && title[title.length - 1 - closing] === '#') closing += 1
      if (
        closing > 0 &&
        (closing === title.length || /[ \t]/.test(title[title.length - closing - 1]!))
      ) {
        title = title.slice(0, title.length - closing).trimEnd()
      }
      flushParagraph()
      flushList()
      if (title === '') {
        continue
      }
      blocks.push({
        type: 'heading',
        level: heading[1]!.length === 3 ? 3 : 2,
        children: parseInline(title),
      })
      continue
    }

    const bullet = BULLET.exec(line)
    const numbered = bullet ? null : NUMBERED.exec(line)
    if (bullet || numbered) {
      flushParagraph()
      const ordered = numbered !== null
      if (list && list.ordered !== ordered) {
        flushList()
      }
      if (!list) {
        list = { ordered, start: numbered ? Math.min(Number(numbered[1]), 999_999) : 1, items: [] }
      }
      list.items.push(bullet ? bullet[1]! : numbered![2]!)
      continue
    }

    const continuation = list ? CONTINUATION.exec(line) : null
    if (list && continuation) {
      list.items[list.items.length - 1] += `\n${continuation[1]!.trim()}`
      continue
    }

    flushList()
    paragraph.push(line.trim())
  }
  flushParagraph()
  flushList()
  return blocks
}

/** Lines of one paragraph: line breaks between them. */
function parseLines(lines: string[]): MarkdownInline[] {
  return parseInline(lines.join('\n'))
}

/** Inline formatting of one block; a newline is a line break. */
export function parseInline(text: string, depth = 0, insideLink = false): MarkdownInline[] {
  const nodes: MarkdownInline[] = []
  let buffer = ''
  // Positions after which a closing marker certainly does not exist (each search fails at most once per marker).
  const missing = new Map<string, number>()

  const flush = (): void => {
    if (buffer) {
      const last = nodes[nodes.length - 1]
      if (last?.type === 'text') {
        last.text += buffer
      } else {
        nodes.push({ type: 'text', text: buffer })
      }
      buffer = ''
    }
  }
  const find = (marker: string, from: number, valid: (at: number) => boolean): number => {
    if ((missing.get(marker) ?? Infinity) <= from) {
      return -1
    }
    for (let at = text.indexOf(marker, from); at !== -1; at = text.indexOf(marker, at + 1)) {
      if (valid(at)) {
        return at
      }
    }
    missing.set(marker, from)
    return -1
  }

  let i = 0
  while (i < text.length) {
    const char = text[i]!

    if (char === '\\' && i + 1 < text.length && ESCAPABLE.has(text[i + 1]!)) {
      buffer += text[i + 1]
      i += 2
      continue
    }

    if (char === '\n') {
      flush()
      nodes.push({ type: 'break' })
      i += 1
      continue
    }

    if (char === '[' && !insideLink) {
      const close = find('](', i + 1, () => true)
      const end = close === -1 ? -1 : find(')', close + 2, () => true)
      const label = close === -1 ? '' : text.slice(i + 1, close)
      if (end !== -1 && !label.includes('[') && label.trim() !== '') {
        const target = safeHref(text.slice(close + 2, end))
        const children = parseInline(label, depth + 1, true)
        flush()
        if (target) {
          nodes.push({ type: 'link', href: target.href, external: target.external, children })
        } else {
          // Not an address we allow: only its text stays.
          nodes.push(...children)
        }
        i = end + 1
        continue
      }
    }

    if ((char === '*' || char === '_') && depth < MAX_DEPTH) {
      const double = text[i + 1] === char
      const marker = double ? char + char : char
      const start = i + marker.length
      const opens = start < text.length && !/\s/.test(text[start]!)
      // "_" inside a word (snake_case) is not emphasis.
      const wordBefore = char === '_' && i > 0 && /[\p{L}\p{N}]/u.test(text[i - 1]!)
      if (opens && !wordBefore) {
        let close = find(marker, start + 1, (at) => {
          if (/\s/.test(text[at - 1]!)) return false
          if (!double && text[at + 1] === char) return false
          return !(char === '_' && at + 1 < text.length && /[\p{L}\p{N}]/u.test(text[at + 1]!))
        })
        if (close !== -1) {
          // "***" closing "**" after an inner "*": the inner one closes first.
          while (double && text[close + 2] === char) close += 1
          flush()
          const children = parseInline(text.slice(start, close), depth + 1, insideLink)
          nodes.push(double ? { type: 'strong', children } : { type: 'em', children })
          i = close + marker.length
          continue
        }
      }
      buffer += marker
      i += marker.length
      continue
    }

    buffer += char
    i += 1
  }
  flush()
  return nodes
}

/** The plain text of inline nodes (for labels and tests). */
export function inlineText(nodes: MarkdownInline[]): string {
  return nodes
    .map((node) =>
      node.type === 'text' ? node.text : node.type === 'break' ? '\n' : inlineText(node.children),
    )
    .join('')
}
