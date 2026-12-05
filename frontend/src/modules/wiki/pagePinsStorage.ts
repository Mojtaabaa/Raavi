/** Client-side recent visits and favorites (P1.01 v1 — no server prefs yet). */
export interface PinnedPage {
  id: string
  spaceKey: string
  title: string
  slug?: string
  visitedAt?: string
}

const MAX_RECENT = 12
const MAX_FAVORITES = 48

function scopeKey(tenantSlug: string | undefined, userId: string | undefined) {
  if (!tenantSlug || !userId) return null
  return `raavi.pages.${tenantSlug}.${userId}`
}

function readJson<T>(raw: string | null): T[] {
  if (!raw) return []
  try {
    const parsed = JSON.parse(raw) as T[]
    return Array.isArray(parsed) ? parsed : []
  } catch {
    return []
  }
}

export function recordRecentPage(
  tenantSlug: string | undefined,
  userId: string | undefined,
  page: Omit<PinnedPage, 'visitedAt'>,
) {
  const key = scopeKey(tenantSlug, userId)
  if (!key || typeof localStorage === 'undefined') return
  const now = new Date().toISOString()
  const list = readJson<PinnedPage>(localStorage.getItem(`${key}.recent`)).filter((p) => p.id !== page.id)
  list.unshift({ ...page, visitedAt: now })
  localStorage.setItem(`${key}.recent`, JSON.stringify(list.slice(0, MAX_RECENT)))
}

export function listRecentPages(tenantSlug: string | undefined, userId: string | undefined): PinnedPage[] {
  const key = scopeKey(tenantSlug, userId)
  if (!key || typeof localStorage === 'undefined') return []
  return readJson<PinnedPage>(localStorage.getItem(`${key}.recent`))
}

export function listFavoritePages(tenantSlug: string | undefined, userId: string | undefined): PinnedPage[] {
  const key = scopeKey(tenantSlug, userId)
  if (!key || typeof localStorage === 'undefined') return []
  return readJson<PinnedPage>(localStorage.getItem(`${key}.favorites`))
}

export function writeFavoritePages(tenantSlug: string | undefined, userId: string | undefined, pages: PinnedPage[]) {
  const key = scopeKey(tenantSlug, userId)
  if (!key || typeof localStorage === 'undefined') return
  localStorage.setItem(`${key}.favorites`, JSON.stringify(pages.slice(0, MAX_FAVORITES)))
}

export function isFavoritePage(tenantSlug: string | undefined, userId: string | undefined, contentId: string): boolean {
  return listFavoritePages(tenantSlug, userId).some((p) => p.id === contentId)
}

export function toggleFavoritePage(
  tenantSlug: string | undefined,
  userId: string | undefined,
  page: Omit<PinnedPage, 'visitedAt'>,
): boolean {
  const key = scopeKey(tenantSlug, userId)
  if (!key || typeof localStorage === 'undefined') return false
  const favKey = `${key}.favorites`
  const list = readJson<PinnedPage>(localStorage.getItem(favKey))
  const idx = list.findIndex((p) => p.id === page.id)
  if (idx >= 0) {
    list.splice(idx, 1)
    localStorage.setItem(favKey, JSON.stringify(list))
    return false
  }
  list.unshift(page)
  localStorage.setItem(favKey, JSON.stringify(list.slice(0, MAX_FAVORITES)))
  return true
}

export function removeFavoritePage(tenantSlug: string | undefined, userId: string | undefined, contentId: string) {
  const key = scopeKey(tenantSlug, userId)
  if (!key || typeof localStorage === 'undefined') return
  const favKey = `${key}.favorites`
  const list = readJson<PinnedPage>(localStorage.getItem(favKey)).filter((p) => p.id !== contentId)
  localStorage.setItem(favKey, JSON.stringify(list))
}