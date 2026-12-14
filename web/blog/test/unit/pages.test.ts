import { describe, expect, it } from 'vitest'
import {
  blogPages,
  LIST_PAGE_SIZE,
  listPagePath,
  pageCount,
  parsePageNumber,
} from '~~/lib/blog/pages'
import type { DeliveryCategory } from '~~/lib/delivery/types'
import { listItem } from './support'

const many = (count: number) =>
  Array.from({ length: count }, (_, index) =>
    listItem({
      slug: `przepis-${index}`,
      tags: ['na zakwasie'],
      updatedAt: `2026-12-${String((index % 28) + 1).padStart(2, '0')}T08:00:00+00:00`,
    }),
  )

describe('list pages', () => {
  it('has addresses from the route map; page 1 without a number', () => {
    expect(listPagePath('recipes', 1)).toBe('/przepisy')
    expect(listPagePath('recipes', 2)).toBe('/przepisy/strona/2')
    expect(listPagePath('category', 3, 'zupy')).toBe('/kategorie/zupy/3')
    expect(listPagePath('tag', 1, 'na-zakwasie')).toBe('/tagi/na-zakwasie')
  })

  it('accepts page numbers from 2 up only', () => {
    expect(parsePageNumber('2')).toBe(2)
    expect(parsePageNumber('1')).toBeNull()
    expect(parsePageNumber('02')).toBeNull()
    expect(parsePageNumber('abc')).toBeNull()
    expect(parsePageNumber(undefined)).toBeNull()
  })

  it(`splits lists by ${LIST_PAGE_SIZE}`, () => {
    expect(pageCount(0)).toBe(1)
    expect(pageCount(24)).toBe(1)
    expect(pageCount(25)).toBe(2)
  })
})

describe('all pages of the blog', () => {
  const categories: DeliveryCategory[] = [
    { name: 'Zupy', slug: 'zupy', recipeCount: 30 },
    { name: 'Przetwory', slug: 'przetwory', recipeCount: 0 },
  ]

  it('includes every list page (with its own last change), recipes, tags and texts', () => {
    const pages = blogPages({ about: 'O nas', privacyPolicy: null }, categories, many(30))
    const paths = pages.map((page) => page.path)
    expect(paths).toContain('/przepisy/strona/2')
    expect(paths).toContain('/kategorie/zupy/2')
    expect(paths).toContain('/tagi/na-zakwasie/2')
    expect(paths).toContain('/przepisy/przepis-29')
    expect(paths).toContain('/o-blogu')
    expect(paths).not.toContain('/polityka-prywatnosci')
    expect(paths).not.toContain('/kategorie/przetwory')
    expect(new Set(paths).size).toBe(paths.length)
    expect(pages.find((page) => page.path === '/szukaj')?.indexed).toBe(false)
    expect(pages.find((page) => page.path === '/przepisy/strona/2')?.lastmod).toBe(
      '2026-12-28T08:00:00+00:00',
    )
  })
})
