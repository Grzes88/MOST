/**
 * The API address from `VITE_API_BASE_URL` (e.g. `https://api.goodpages.eu`), without a trailing slash.
 * Empty or unset: relative paths (`/api/...`), as in local development behind the Vite proxy.
 */
export function normalizeBaseUrl(value: string | undefined): string {
  const trimmed = value?.trim() ?? ''
  return trimmed.replace(/\/+$/, '')
}

/** Joins the base address and an API path that starts with `/`. */
export function apiUrl(baseUrl: string, path: string): string {
  return `${baseUrl}${path}`
}
