// Copy and share without packages: the Clipboard API, the Web Share API (phones), and nothing else.

/** Copies text; false when the browser refuses (no permission, insecure page). */
export async function copyText(text: string): Promise<boolean> {
  try {
    await navigator.clipboard.writeText(text)
    return true
  } catch {
    return false
  }
}

export type ShareResult = 'shared' | 'copied' | 'failed' | 'cancelled'

/** The system share sheet when there is one, otherwise the link is copied. */
export async function shareLink(title: string, url: string): Promise<ShareResult> {
  if (typeof navigator.share === 'function') {
    try {
      await navigator.share({ title, url })
      return 'shared'
    } catch (error) {
      if (error instanceof DOMException && error.name === 'AbortError') return 'cancelled'
    }
  }
  return (await copyText(url)) ? 'copied' : 'failed'
}

/** The print dialog (print CSS in main.css keeps only the ingredients and the steps). */
export function printPage(): void {
  window.print()
}
