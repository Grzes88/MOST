// Title, description, canonical address (domain from /site + path from the route map), Open Graph and Twitter Card
// of a blog page (spec 006, "SEO"). Without a domain (not set yet) there is no canonical address.
import type { MaybeRefOrGetter } from 'vue'

export interface BlogSeo {
  title: MaybeRefOrGetter<string>
  description: MaybeRefOrGetter<string | null>
  /** The page's own address from the route map (every list page is its own canonical page). */
  path: MaybeRefOrGetter<string>
  image?: MaybeRefOrGetter<string | null>
  type?: 'website' | 'article'
  noindex?: boolean
}

export function useBlogSeo(seo: BlogSeo): void {
  const layout = useNuxtData<{ site: { name: string; origin: string | null } }>('layout').data
  const origin = computed(() => layout.value?.site.origin ?? null)
  const url = computed(() =>
    origin.value ? new URL(toValue(seo.path), origin.value).href : undefined,
  )
  const description = computed(() => toValue(seo.description) ?? undefined)
  const image = computed(() => (seo.image ? toValue(seo.image) : null) ?? undefined)

  useHead({
    title: () => toValue(seo.title),
    link: () => (url.value ? [{ rel: 'canonical', href: url.value }] : []),
  })
  useSeoMeta({
    description,
    robots: seo.noindex ? 'noindex, follow' : undefined,
    ogType: seo.type ?? 'website',
    ogTitle: () => toValue(seo.title) || layout.value?.site.name,
    ogDescription: description,
    ogUrl: url,
    ogImage: image,
    ogSiteName: () => layout.value?.site.name,
    ogLocale: 'pl_PL',
    twitterCard: () => (image.value ? 'summary_large_image' : 'summary'),
  })
}
