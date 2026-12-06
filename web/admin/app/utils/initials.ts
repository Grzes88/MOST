/** Up to two letters for a workspace tile: "Moja Kuchnia" → "MK", "Demo: Kawiarnia" → "DK", "Szprycha" → "SZ". */
export function initials(name: string): string {
  const words = name.match(/[\p{L}\p{N}]+/gu) ?? []
  const first = words[0] ?? ''
  if (words.length === 1) {
    return first.slice(0, 2).toUpperCase()
  }
  return words
    .slice(0, 2)
    .map((word) => word.charAt(0))
    .join('')
    .toUpperCase()
}

/** Tile colors from the mock-ups; the same name always gets the same color. */
export const TILE_COLORS = [
  '#1F5C43',
  '#B45309',
  '#1E3A5F',
  '#6B7280',
  '#C2410C',
  '#14402E',
] as const

export function tileColor(key: string): string {
  let hash = 0
  for (const char of key) {
    hash = (hash * 31 + (char.codePointAt(0) ?? 0)) >>> 0
  }
  return TILE_COLORS[hash % TILE_COLORS.length] ?? TILE_COLORS[0]
}
