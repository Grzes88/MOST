// Text search of MOST, shared by the blog (recipe search) and the panel (ingredient picker). Compared without Polish
// diacritics (`zurek` = `żurek`) and loosely for Polish endings: a query word matches any word of the text that
// starts with its stem, the word without its last letter (4–5 letters: `zupa` finds `zupy`) or last two (6+:
// `majeranek` finds `majeranku`). Every query word must match. Pure TypeScript, no Vue: also used by the blog build.
// Tests: web/admin/test/unit/sharedSearch.test.ts.

const EXTRA: Record<string, string> = { ł: 'l', Ł: 'l', ß: 'ss', æ: 'ae', ø: 'o', œ: 'oe' }

/** Lower case, no diacritics (ą→a, ł→l), single spaces: the form both the index and the query are compared in. */
export function foldText(value: string): string {
  return value
    .replace(/[łŁßæøœ]/g, (char) => EXTRA[char] ?? char)
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim()
}

/** The words of a text in the folded form: `Żurek, 2 jajka` → `zurek`, `2`, `jajka`. */
export function searchWords(text: string): string[] {
  return foldText(text)
    .split(/[^a-z0-9]+/)
    .filter(Boolean)
}

/** The beginning a word of the text must have to match a query word. */
export function searchStem(word: string): string {
  if (word.length >= 6) return word.slice(0, -2)
  return word.length >= 4 ? word.slice(0, -1) : word
}

/** Whether every word of the query matches a word of the text; a query without words matches everything. */
export function matchesQuery(text: string, query: string): boolean {
  const stems = searchWords(query).map(searchStem)
  if (stems.length === 0) return true
  const textWords = searchWords(text)
  return stems.every((stem) => textWords.some((word) => word.startsWith(stem)))
}
