import type { DeliveryDifficulty } from '~~/lib/delivery/types'

/** The level of a recipe in words ("łatwy", "średni", "trudny"), or '' without one. */
export function useDifficultyLabel(difficulty: () => DeliveryDifficulty | null) {
  const { t } = useI18n()
  return computed(() => {
    switch (difficulty()) {
      case 'Easy':
        return t('recipe.difficulty.Easy')
      case 'Medium':
        return t('recipe.difficulty.Medium')
      case 'Hard':
        return t('recipe.difficulty.Hard')
      default:
        return ''
    }
  })
}
