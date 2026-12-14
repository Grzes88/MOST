import { parsePageNumber } from '~~/lib/blog/pages'

/** The page number of a list page from its address (2 and up); anything else is a missing page. */
export function usePageNumber(): number {
  const page = parsePageNumber(useRoute().params.page)
  if (page === null) {
    throw createError({ statusCode: 404, fatal: true })
  }
  return page
}
