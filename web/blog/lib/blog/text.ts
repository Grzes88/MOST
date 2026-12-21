// Slugs of tags for addresses. Folding without Polish diacritics is shared with the panel (web/shared/text/search.ts).
import { foldText } from '../../../shared/text/search'

/** Address form of a tag: `na zakwasie` → `na-zakwasie`, `Kuchnia polska` → `kuchnia-polska`. */
export function tagSlug(tag: string): string {
  return foldText(tag)
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
}
