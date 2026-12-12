import { mostPath, type MostRouteArgs } from '../../../shared/routes/map'

type BlogRouteName = 'blog.home' | 'blog.recipe' | 'blog.about' | 'blog.privacy'

/**
 * Absolute address of a blog page on the blog's domain (spec 006b): the path comes from the route map (group
 * `blog`), the domain from the blog settings. Null without a domain: the panel shows no "Zobacz na blogu" then.
 */
export function blogLink<Name extends BlogRouteName>(
  domain: string | null | undefined,
  name: Name,
  ...args: MostRouteArgs<Name>
): string | null {
  return domain ? `https://${domain}${mostPath(name, ...args)}` : null
}
