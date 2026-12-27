/** Short anonymous page URL path (`/p/{spaceKey}/{slug}`). */
export function publicPagePath(spaceKey: string, slug: string) {
  return `/p/${encodeURIComponent(spaceKey)}/${encodeURIComponent(slug)}`
}

export function publicPageUrl(spaceKey: string, slug: string) {
  return `${window.location.origin}${publicPagePath(spaceKey, slug)}`
}