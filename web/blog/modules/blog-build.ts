// The build of the blog around `nuxt generate` (spec 006c):
//   1. before the app is built: loads the data once (lib/build/data.ts) and writes the accent color of the blog
//      (/site) into a generated stylesheet, so no style is inline (CSP style-src 'self');
//   2. prerendering: every page of the blog from the data (lib/blog/pages.ts), no link crawling;
//   3. after it: sitemap.xml, robots.txt, search-index.json, build-info.json, staticwebapp.config.json.
// Outside `nuxt generate` (dev, tests, prepare) it does nothing; the default accent is in main.css.
import { addTemplate, defineNuxtModule } from 'nuxt/kit'
import { blogPages } from '../lib/blog/pages'
import { loadBuildData, type BlogBuildData } from '../lib/build/data'
import { accentCss, assertImageOrigins, writeBlogFiles } from '../lib/build/output'
import { deliveryFromEnv, mediaOriginFromEnv } from '../lib/delivery/env'

export default defineNuxtModule({
  meta: { name: 'most-blog-build' },
  setup(_options, nuxt) {
    // Set by `nuxt generate` (not in the public types of NuxtOptions).
    if (!(nuxt.options as { _generate?: boolean })._generate) return

    let data: BlogBuildData | undefined
    const mediaOrigin = mediaOriginFromEnv()

    nuxt.hook('modules:done', async () => {
      data = await loadBuildData(deliveryFromEnv())
      assertImageOrigins(data, mediaOrigin)
    })

    const theme = addTemplate({
      filename: 'blog-theme.css',
      write: true,
      getContents: () => {
        if (!data) throw new Error('The blog data was not loaded.')
        return accentCss(data.site.accentColor)
      },
    })
    nuxt.options.css.push(theme.dst)

    nuxt.hook('prerender:routes', ({ routes }) => {
      if (!data) throw new Error('The blog data was not loaded.')
      for (const page of blogPages(data.site, data.categories, data.recipes)) {
        routes.add(page.path)
      }
    })

    nuxt.hook('nitro:init', (nitro) => {
      nitro.hooks.hook('close', () => {
        if (nitro.options.static && data) {
          writeBlogFiles(nitro.options.output.publicDir, data, mediaOrigin)
        }
      })
    })
  },
})
