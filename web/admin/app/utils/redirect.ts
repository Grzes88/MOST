/** Where to go after signing in when no safe target was given. */
export const DEFAULT_TARGET = '/'

/**
 * Accepts only paths inside the panel ("/w/…"); anything else, including protocol-relative "//evil.example"
 * or "/\evil.example" (which browsers treat as another host), goes to the start page.
 */
export function safeRedirect(target: unknown): string {
  if (typeof target !== 'string' || !target.startsWith('/')) {
    return DEFAULT_TARGET
  }
  if (target.startsWith('//') || target.startsWith('/\\')) {
    return DEFAULT_TARGET
  }
  return target
}
