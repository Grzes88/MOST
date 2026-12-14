// The data of the blog's pages, only while pages are prerendered (server side of `nuxt generate`): the Delivery API
// client and its build key never reach the browser bundle. Pages read it through useBlogPage().
import { createBlogData } from '~~/lib/blog/pageData'
import { deliveryFromEnv } from '~~/lib/delivery/env'

export default defineNuxtPlugin(() => ({
  provide: { blogData: createBlogData(deliveryFromEnv()) },
}))
