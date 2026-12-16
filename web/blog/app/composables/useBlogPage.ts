import type { BlogData } from '~~/lib/blog/pageData'

/**
 * Data of a blog page: computed while the page is prerendered, then read from the page's payload in the browser
 * (the browser never calls the API). `null` from the loader = no such page (404).
 */
export async function useBlogPage<T>(key: string, load: (data: BlogData) => Promise<T | null>) {
  const nuxtApp = useNuxtApp()
  const { data, error } = await useAsyncData(key, async () => {
    const blog = nuxtApp.$blogData
    const result = blog ? await load(blog) : null
    if (result === null) {
      throw createError({ statusCode: 404, statusMessage: 'Not Found' })
    }
    return result
  })
  if (error.value || !data.value) {
    throw createError({ statusCode: error.value?.statusCode ?? 404, fatal: true })
  }
  return data as Ref<T>
}
