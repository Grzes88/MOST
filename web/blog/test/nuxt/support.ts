import { flushPromises } from '@vue/test-utils'
import { toRecipeView, type RecipeView } from '~~/lib/blog/view'
import type { DeliveryRecipe } from '~~/lib/delivery/types'
import zurekJson from '../fixtures/delivery/recipes/zurek-na-domowym-zakwasie.json'

export const zurek = (): RecipeView => toRecipeView(zurekJson as unknown as DeliveryRecipe)

export async function settle(): Promise<void> {
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}
