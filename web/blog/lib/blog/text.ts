// Text helpers of the blog: search without Polish diacritics (`zurek` finds `żurek`) and slugs of tags for addresses.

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

/** Address form of a tag: `na zakwasie` → `na-zakwasie`, `Kuchnia polska` → `kuchnia-polska`. */
export function tagSlug(tag: string): string {
  return foldText(tag)
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
}
