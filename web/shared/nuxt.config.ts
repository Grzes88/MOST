// Shared layer of the MOST apps (panel now, the blog from 006b): the route map and useMostLink.
// The app registers the routes of its group in its own nuxt.config.ts:
//   extends: ['../shared'], modules: [[mostRoutesModule, { group: 'panel' }]]
// (routes/module.ts; docs/frontend.md, "Strony i routing").
export default defineNuxtConfig({})
