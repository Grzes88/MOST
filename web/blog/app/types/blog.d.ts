import type { BlogData } from '~~/lib/blog/pageData'

declare module '#app' {
  interface NuxtApp {
    /** Only on the server while prerendering (plugins/blog.server.ts); undefined in the browser. */
    $blogData?: BlogData
  }
}

export {}
