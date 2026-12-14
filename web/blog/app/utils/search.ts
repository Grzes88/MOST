// Search in the browser over search-index.json (written by the build). Compared without Polish diacritics
// (`zurek` = `żurek`) and loosely for Polish endings: a query word matches any word that starts with its stem, the
// word without its last letter (4–5 letters: `zupa` finds `zupy`) or last two (6+: `majeranek` finds
// `majeranku`). Every query word must match.
// Tests: test/unit/search.test.ts.
import { foldText } from '~~/lib/blog/text'
import type { SearchEntry } from '~~/lib/blog/view'

export const SEARCH_INDEX_FILE = '/search-index.json'

const words = (text: string) => text.split(/[^a-z0-9]+/).filter(Boolean)

/** The beginning a word of the text must have to match a query word. */
export function searchStem(word: string): string {
  if (word.length >= 6) return word.slice(0, -2)
  return word.length >= 4 ? word.slice(0, -1) : word
}

export function searchRecipes(entries: SearchEntry[], query: string): SearchEntry[] {
  const stems = words(foldText(query)).map(searchStem)
  if (stems.length === 0) return []
  const matchesAll = (text: string) => {
    const textWords = words(text)
    return stems.every((stem) => textWords.some((word) => word.startsWith(stem)))
  }
  // Matches in the title first, then the index order (newest first).
  return entries
    .map((entry, index) => ({ entry, index, inTitle: matchesAll(foldText(entry.title)) }))
    .filter(({ entry, inTitle }) => inTitle || matchesAll(entry.text))
    .sort((a, b) => Number(b.inTitle) - Number(a.inTitle) || a.index - b.index)
    .map(({ entry }) => entry)
}
