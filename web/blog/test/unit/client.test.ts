import { describe, expect, it, vi } from 'vitest'
import { createDeliveryClient, DeliveryError } from '~~/lib/delivery/client'
import { fixtureTransport } from '~~/lib/delivery/fixture'
import { fixtureDir } from './support'

describe('Delivery client', () => {
  it('sends the build key only as the X-Most-Build-Key header', async () => {
    const transport = vi.fn(async () => ({ name: 'Blog' }))
    const client = createDeliveryClient({ transport, buildKey: 'secret-key' })
    await client.site()
    expect(transport).toHaveBeenCalledWith('site', {
      Accept: 'application/json',
      'X-Most-Build-Key': 'secret-key',
    })
  })

  it('sends no key header without a key', async () => {
    const transport = vi.fn(async () => ({}))
    await createDeliveryClient({ transport }).site()
    expect(transport).toHaveBeenCalledWith('site', { Accept: 'application/json' })
  })

  it('reads every page of a list, and each path once', async () => {
    const transport = vi.fn(async (path: string) => {
      const page = Number(new URLSearchParams(path.split('?')[1]).get('page'))
      return { items: [`item ${page}`], page, pageSize: 100, totalCount: 3, totalPages: 3 }
    })
    const client = createDeliveryClient({ transport })
    expect(await client.recipes()).toEqual(['item 1', 'item 2', 'item 3'])
    await client.recipes()
    expect(transport).toHaveBeenCalledTimes(3)
    expect(transport.mock.calls[0]?.[0]).toBe('recipes?page=1&pageSize=100')
  })

  it('never puts the key into an error', async () => {
    const client = createDeliveryClient({
      transport: async (path) => {
        throw new DeliveryError(path, 404)
      },
      buildKey: 'secret-key',
    })
    const error = await client.recipe('nie-ma').catch((caught: unknown) => caught)
    expect(error).toBeInstanceOf(DeliveryError)
    expect(String((error as Error).message)).not.toContain('secret-key')
  })
})

describe('fixture transport', () => {
  const client = createDeliveryClient({ transport: fixtureTransport(fixtureDir) })

  it('answers like the API: newest first, related from the category, 404', async () => {
    const recipes = await client.recipes()
    expect(recipes[0]?.slug).toBe('zurek-na-domowym-zakwasie')
    const related = await client.related('zurek-na-domowym-zakwasie')
    expect(related.map((recipe) => recipe.category?.slug)).toEqual(['zupy', 'zupy', 'zupy'])
    await expect(client.recipe('nie-ma')).rejects.toBeInstanceOf(DeliveryError)
  })

  it('uses only the fictional domain', async () => {
    const site = await client.site()
    expect(site.domain).toBe('blog.example')
    expect(site.contactEmail).toMatch(/@blog\.example$/)
    const recipe = await client.recipe('zurek-na-domowym-zakwasie')
    expect(
      recipe.image?.variants.every((variant) =>
        variant.url.startsWith('https://media.blog.example/'),
      ),
    ).toBe(true)
  })
})
