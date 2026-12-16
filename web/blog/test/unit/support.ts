import { fileURLToPath } from 'node:url'
import { createDeliveryClient, type DeliveryClient } from '~~/lib/delivery/client'
import { fixtureTransport } from '~~/lib/delivery/fixture'
import type { DeliveryRecipe, DeliveryRecipeListItem } from '~~/lib/delivery/types'

export const fixtureDir = fileURLToPath(new URL('../fixtures/delivery', import.meta.url))

export function fixtureClient(): DeliveryClient {
  return createDeliveryClient({ transport: fixtureTransport(fixtureDir) })
}

/** A list item with sensible defaults, for paging and grouping tests. */
export function listItem(overrides: Partial<DeliveryRecipeListItem> = {}): DeliveryRecipeListItem {
  return {
    slug: 'zupa',
    title: 'Zupa',
    summary: 'Opis.',
    image: null,
    category: { name: 'Zupy', slug: 'zupy' },
    tags: [],
    servings: 4,
    difficulty: 'Easy',
    times: {
      prepMinutes: 10,
      cookMinutes: 20,
      totalMinutes: 30,
      prepTime: 'PT10M',
      cookTime: 'PT20M',
      totalTime: 'PT30M',
    },
    publishedAt: '2026-12-01T08:00:00+00:00',
    updatedAt: '2026-12-01T08:00:00+00:00',
    ...overrides,
  }
}

export async function fixtureRecipe(slug = 'zurek-na-domowym-zakwasie'): Promise<DeliveryRecipe> {
  return fixtureClient().recipe(slug)
}
