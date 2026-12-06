/**
 * Polish plural rule for vue-i18n (`t('key', count)` with three forms "one | few | many"):
 * 1 → one, 2–4 (except 12–14) → few, everything else → many. With two forms: 1 → first, otherwise second.
 */
export function polishPluralRule(choice: number, choicesLength: number): number {
  if (choicesLength < 3) {
    return choice === 1 ? 0 : 1
  }

  const lastDigit = choice % 10
  const lastTwoDigits = choice % 100

  if (choice === 1) {
    return 0
  }
  if (lastDigit >= 2 && lastDigit <= 4 && (lastTwoDigits < 12 || lastTwoDigits > 14)) {
    return 1
  }
  return 2
}
