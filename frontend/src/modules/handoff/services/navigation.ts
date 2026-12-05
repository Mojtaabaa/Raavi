/** Open external AI site synchronously from a user gesture (popup-safe). */
export function openHandoffDestination(baseUrl: string): Window | null {
  const url = baseUrl.trim()
  if (!url) return null
  try {
    const parsed = new URL(url)
    if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') return null
    return window.open(parsed.href, '_blank', 'noopener,noreferrer')
  } catch {
    return null
  }
}

export function isSafeHandoffUrl(url: string): boolean {
  try {
    const parsed = new URL(url.trim())
    return parsed.protocol === 'http:' || parsed.protocol === 'https:'
  } catch {
    return false
  }
}