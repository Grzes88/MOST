// What the reader set on a recipe, kept in localStorage per recipe (no cookies): servings, the step of the cooking
// mode and its running timers. Restored after the page is shown (the prerendered HTML has the base servings), so
// reopening the tab or coming back later continues where the reader stopped.
import { clampServings } from '~~/lib/blog/quantity'
import { parseRecipeState, type RecipeTimer } from '~/utils/recipeState'

const STORAGE_PREFIX = 'most-blog:recipe:'

export function useRecipeState(slug: string, baseServings: number | null, stepCount: number) {
  const servings = ref(clampServings(baseServings, baseServings))
  const step = ref(0)
  const timers = ref<RecipeTimer[]>([])
  const key = STORAGE_PREFIX + slug

  onMounted(() => {
    let saved: string | null = null
    try {
      saved = localStorage.getItem(key)
    } catch {
      // Storage blocked (private mode, settings): the page works without remembering.
    }
    const state = parseRecipeState(saved, baseServings, stepCount, Date.now())
    if (state) {
      servings.value = state.servings
      step.value = state.step
      timers.value = state.timers
    }

    watch(
      [servings, step, timers],
      () => {
        try {
          localStorage.setItem(
            key,
            JSON.stringify({ servings: servings.value, step: step.value, timers: timers.value }),
          )
        } catch {
          // Full or blocked storage: nothing to do.
        }
      },
      { deep: true },
    )
  })

  return { servings, step, timers }
}
