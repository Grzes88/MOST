/**
 * The API address from `NUXT_PUBLIC_API_BASE` (runtimeConfig.public.apiBase) (e.g. `https://api.goodpages.eu`), without a trailing slash.
 * Empty or unset: relative paths (`/api/...`), as in local development behind the dev server proxy.
 */
export function normalizeBaseUrl(value: string | undefined): string {
  const trimmed = value?.trim() ?? ''
  return trimmed.replace(/\/+$/, '')
}

/** Joins the base address and an API path that starts with `/`. */
export function apiUrl(baseUrl: string, path: string): string {
  return `${baseUrl}${path}`
}
