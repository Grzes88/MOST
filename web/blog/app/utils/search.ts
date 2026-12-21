// Search in the browser over search-index.json (written by the build). The matching rule (no Polish diacritics,
// loose Polish endings, every query word must match) is shared with the panel: web/shared/text/search.ts.
// Tests: test/unit/search.test.ts.
import { matchesQuery, searchWords } from '../../../shared/text/search'
import type { SearchEntry } from '~~/lib/blog/view'

export const SEARCH_INDEX_FILE = '/search-index.json'

export function searchRecipes(entries: SearchEntry[], query: string): SearchEntry[] {
  if (searchWords(query).length === 0) return []
  // Matches in the title first, then the index order (newest first).
  return entries
    .map((entry, index) => ({ entry, index, inTitle: matchesQuery(entry.title, query) }))
    .filter(({ entry, inTitle }) => inTitle || matchesQuery(entry.text, query))
    .sort((a, b) => Number(b.inTitle) - Number(a.inTitle) || a.index - b.index)
    .map(({ entry }) => entry)
}
